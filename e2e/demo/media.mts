/** ffmpeg helpers for the montage. */
import { execFileSync, spawnSync } from "node:child_process";
import { mkdirSync, readFileSync, symlinkSync } from "node:fs";
import { join } from "node:path";
import type { Browser } from "@playwright/test";
import ffmpegPath from "ffmpeg-static";
import { CAPTURE_SCALE, DESKTOP, OUTPUT, TIMING } from "./constants.ts";
import type { SceneMeta } from "./recorder.ts";

export const WORK = join(import.meta.dirname, ".work");
const { fps } = OUTPUT;
// The app's own font, from its demo assets.
const FONT = readFileSync(join(import.meta.dirname, "../../moodify-ai-app/Content/demo/figtree-latin.woff2")).toString("base64");
export const X264 = ["-an", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-r", String(fps)];

export const ffmpeg = (...args: string[]) => execFileSync(ffmpegPath as unknown as string, ["-y", "-loglevel", "error", ...args], { stdio: "inherit" });
export const load = (name: string): SceneMeta => JSON.parse(readFileSync(join(WORK, name, "meta.json"), "utf8"));

/** Time (ms) once the cut parts are gone. */
export const outTime = (meta: SceneMeta, t: number) =>
  t - meta.cuts.reduce((sum, [a, b]) => sum + Math.max(0, Math.min(t, b) - a), 0);

export const frameAt = (meta: SceneMeta, t: number) => {
  let file = meta.frames[0].file;
  for (const frame of meta.frames) {
    if (frame.t > t) break;
    file = frame.file;
  }
  return file;
};

/** Turns the unevenly timed frames into a fixed-rate sequence and returns its file pattern. */
export function sequence(build: string, name: string, meta: SceneMeta) {
  const dir = join(build, `seq-${name}`);
  mkdirSync(dir, { recursive: true });
  let n = 0;
  for (let t = 0; t < meta.duration; t += 1000 / fps) {
    if (meta.cuts.some(([a, b]) => t >= a && t < b)) continue;
    symlinkSync(join(WORK, name, frameAt(meta, t)), join(dir, `${String(n++).padStart(5, "0")}.jpg`));
  }
  return join(dir, "%05d.jpg");
}

/** Turns the zoom keyframes into eased zoompan expressions. */
export function zoomFilter(meta: SceneMeta) {
  const { width, height } = meta.size;
  const size = `${width}x${height}`;
  if (!meta.zooms.length) return `scale=${width}:${height}:flags=lanczos`;
  const frames = Math.round((TIMING.zoom / 1000) * fps);
  const curve = (key: "scale" | "x" | "y", initial: number) => {
    let previous = initial;
    let expression = `${initial}`;
    for (const zoom of meta.zooms) {
      const p = `clip((on-${Math.round((outTime(meta, zoom.t) / 1000) * fps)})/${frames},0,1)`;
      expression += `+(${(zoom[key] - previous).toFixed(3)})*${p}*${p}*(3-2*${p})`;
      previous = zoom[key];
    }
    return expression;
  };
  const x = `(${curve("x", width / 2)})*${CAPTURE_SCALE}-iw/zoom/2`;
  const y = `(${curve("y", height / 2)})*${CAPTURE_SCALE}-ih/zoom/2`;
  return `zoompan=z='${curve("scale", 1)}':x='${x}':y='${y}':d=1:s=${size}:fps=${fps}`;
}

export async function render(browser: Browser, file: string, body: string, transparent: boolean) {
  const page = await browser.newPage({ viewport: DESKTOP });
  await page.setContent(`<style>
    @font-face{font-family:Figtree;font-weight:300 900;src:url(data:font/woff2;base64,${FONT})}
    html,body{margin:0;height:100%;font-family:Figtree,sans-serif;color:#fff}
    body{background:${transparent ? "transparent" : "#121212"}}
    .caption{position:fixed;left:50%;top:14px;transform:translateX(-50%);padding:12px 22px;border-radius:999px;
      background:rgba(0,0,0,.9);border:1px solid rgba(29,185,84,.7);font-size:25px;font-weight:600;white-space:nowrap}
    .hook{position:fixed;inset:0;display:flex;align-items:center;justify-content:center;background:rgba(0,0,0,.62);
      font-size:62px;font-weight:800;letter-spacing:-.02em}
    .card{height:100%;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:22px;text-align:center}
    h1{margin:0;font-size:58px;line-height:1.15;letter-spacing:-.02em}
    h2{margin:0;font-size:28px;font-weight:600;color:#1ed760}
    p{margin:0;font-size:26px}
    small{margin-top:26px;font-size:18px;color:#b3b3b3}
  </style>${body}`);
  await page.evaluate(() => document.fonts.ready);
  await page.screenshot({ path: file, omitBackground: transparent });
  await page.close();
  return file;
}

export function still(png: string, seconds: number, fade: boolean) {
  const out = png.replace(/\.png$/, ".mp4");
  const filter = fade ? `fade=t=in:d=0.25,fade=t=out:st=${seconds - 0.25}:d=0.25` : "null";
  ffmpeg("-loop", "1", "-framerate", String(fps), "-t", String(seconds), "-i", png, "-vf", filter, ...X264, "-crf", "12", out);
  return out;
}

/** Stream lines and duration as ffmpeg reports them (ffmpeg-static has no ffprobe). */
export function probe(file: string) {
  const { stderr } = spawnSync(ffmpegPath as unknown as string, ["-hide_banner", "-i", file], { encoding: "utf8" });
  const [, h, m, s] = stderr.match(/Duration: (\d+):(\d+):([\d.]+)/) ?? [];
  return { streams: stderr.match(/Stream #.*/g) ?? [], seconds: Number(h ?? 0) * 3600 + Number(m ?? 0) * 60 + Number(s ?? 0) };
}
