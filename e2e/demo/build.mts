/** Turns the recorded scenes into docs/media and checks length, codec and sizes. */
import { mkdirSync, rmSync, statSync, writeFileSync } from "node:fs";
import { basename, join, resolve } from "node:path";
import { chromium, type Browser } from "@playwright/test";
import { CARDS, DESKTOP, OUTPUT } from "./constants.ts";
import { ffmpeg, load, outTime, probe, render, sequence, still, WORK, X264, zoomFilter } from "./media.mts";

const BUILD = join(WORK, "build");
const MEDIA = resolve(import.meta.dirname, "../../docs/media");
const { fps } = OUTPUT;

/** One scene with its zooms and captions as an intermediate video. */
async function sceneSegment(browser: Browser, name: string) {
  const meta = load(name);
  const out = join(BUILD, `${name}.mp4`);
  const inputs: string[] = [];
  let graph = `[0:v]${zoomFilter(meta)},setsar=1[v0]`;
  for (const [i, caption] of meta.captions.entries()) {
    const png = await render(browser, join(BUILD, `${name}-${i}.png`), `<div class="caption">${caption.text}</div>`, true);
    const start = outTime(meta, caption.start) / 1000;
    const length = (outTime(meta, caption.end) - outTime(meta, caption.start)) / 1000;
    inputs.push("-loop", "1", "-framerate", String(fps), "-t", length.toFixed(2), "-i", png);
    graph +=
      `;[${i + 1}:v]format=rgba,fade=t=in:d=0.2:alpha=1,fade=t=out:st=${(length - 0.2).toFixed(2)}:d=0.2:alpha=1,` +
      `setpts=PTS+${start.toFixed(2)}/TB[c${i}];[v${i}][c${i}]overlay=eof_action=pass[v${i + 1}]`;
  }
  ffmpeg("-framerate", String(fps), "-i", sequence(BUILD, name, meta), ...inputs, "-filter_complex", graph,
    "-map", `[v${meta.captions.length}]`, ...X264, "-crf", "12", out);
  return out;
}

const card = (browser: Browser, name: string, body: string) =>
  render(browser, join(BUILD, `${name}.png`), `<div class="card">${body}</div>`, false);

async function video(browser: Browser, segments: Record<string, string>) {
  // The hook card and the README poster are the same picture.
  const title = await render(browser, join(BUILD, "title.png"), `<div class="hook">${CARDS.hook}</div>`, true);
  const hook = join(BUILD, "hook.png");
  ffmpeg("-i", join(WORK, "hook.png"), "-i", title, "-filter_complex",
    `[0:v]scale=${DESKTOP.width}:${DESKTOP.height}:flags=lanczos[b];[b][1:v]overlay`,
    "-frames:v", "1", "-update", "1", "-y", hook);
  const poster = join(MEDIA, "poster.png");
  ffmpeg("-i", hook, "-frames:v", "1", "-update", "1", poster);

  const parts = [
    still(hook, CARDS.hookSeconds, false),
    still(await card(browser, "context", `<h1>${CARDS.context}</h1>`), CARDS.contextSeconds, true),
    segments.ask, segments.hero, segments["follow-up"], segments.panel, segments.retry,
    still(await card(browser, "outro",
      `<h1>${CARDS.product}</h1><h2>${CARDS.stack}</h2><p>${CARDS.repo}</p><small>${CARDS.note}</small>`), CARDS.outroSeconds, false),
  ];
  const list = join(BUILD, "segments.txt");
  writeFileSync(list, parts.map((s) => `file '${s.replaceAll("\\", "/")}'`).join("\n"));
  const out = join(MEDIA, "demo.mp4");
  ffmpeg("-f", "concat", "-safe", "0", "-i", list, ...X264, "-crf", String(OUTPUT.crf), "-movflags", "+faststart", out);
  return [out, poster];
}

/** Two passes: a palette for this clip, then the GIF. `skip` leaves out seconds at the start. */
function gif(segment: string, file: string, skip: number) {
  const out = join(MEDIA, file);
  const palette = join(BUILD, `${file}.png`);
  const scale = `fps=${OUTPUT.gifFps},scale=${OUTPUT.gifWidth}:-1:flags=lanczos`;
  ffmpeg("-ss", String(skip), "-i", segment, "-vf", `${scale},palettegen=stats_mode=diff`, "-update", "1", palette);
  ffmpeg("-ss", String(skip), "-i", segment, "-i", palette, "-filter_complex",
    `[0:v]${scale}[v];[v][1:v]paletteuse=dither=none:diff_mode=rectangle`, "-loop", "0", out);
  return out;
}

rmSync(BUILD, { recursive: true, force: true });
mkdirSync(BUILD, { recursive: true });
mkdirSync(MEDIA, { recursive: true });
const browser = await chromium.launch({ executablePath: process.env.PLAYWRIGHT_CHROMIUM_PATH || undefined });
const segments: Record<string, string> = {};
for (const name of ["ask", "hero", "follow-up", "panel", "retry"]) segments[name] = await sceneSegment(browser, name);
const files = await video(browser, segments);
await browser.close();
files.push(gif(segments.hero, "chat-to-playlist.gif", 0.7), gif(segments["follow-up"], "follow-up.gif", 1.4));

const errors: string[] = [];
let total = 0;
for (const file of files) {
  const name = basename(file);
  const { size } = statSync(file);
  total += size;
  const { streams, seconds } = probe(file);
  console.log(`${name}: ${(size / 1e6).toFixed(2)} MB${name.endsWith(".png") ? "" : `, ${seconds.toFixed(1)} s`}`);
  if (name.endsWith(".mp4")) {
    if (size >= OUTPUT.limits.video) errors.push(`${name} is too large`);
    if (streams.length !== 1 || !/h264.*yuv420p/.test(streams[0])) errors.push(`${name} must be one H.264 yuv420p stream`);
    if (seconds < OUTPUT.seconds.min || seconds > OUTPUT.seconds.max) errors.push(`${name} is ${seconds.toFixed(1)} s long`);
  }
  if (name.endsWith(".gif") && size >= OUTPUT.limits.gif) errors.push(`${name} is too large`);
}
console.log(`total: ${(total / 1e6).toFixed(2)} MB`);
if (total >= OUTPUT.limits.total) errors.push("docs/media is too large");
if (errors.length) {
  console.error(errors.join("\n"));
  process.exit(1);
}
