import { mkdirSync, rmSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { expect, type Browser, type Locator, type Page } from "@playwright/test";
import { login, watchProblems } from "../app";
import { CAPTURE_SCALE, DESKTOP, TIMING } from "./constants";

export const WORK_DIR = join(__dirname, ".work");

/** Frames and montage notes of one scene; times are ms from its start. */
export interface SceneMeta {
  size: { width: number; height: number };
  duration: number;
  frames: { file: string; t: number }[];
  captions: { text: string; start: number; end: number }[];
  zooms: { t: number; scale: number; x: number; y: number }[];
  cuts: [number, number][];
  marks: Record<string, number>;
}

/** Cursor and click ring for the recording only; they never catch clicks. */
function cursorScript() {
  const install = () => {
    const style = document.createElement("style");
    style.textContent = `::-webkit-scrollbar{display:none}
      #demo-cursor{position:fixed;left:0;top:0;width:24px;height:24px;z-index:2147483647;pointer-events:none}
      .demo-ring{position:fixed;width:36px;height:36px;margin:-18px;border-radius:50%;border:3px solid #fff;
        z-index:2147483646;pointer-events:none;animation:demo-ring .45s ease-out forwards}
      @keyframes demo-ring{from{transform:scale(.3);opacity:1}to{transform:scale(1.2);opacity:0}}`;
    document.head.appendChild(style);
    const cursor = document.createElement("div");
    cursor.id = "demo-cursor";
    cursor.innerHTML = `<svg width="24" height="24" viewBox="0 0 24 24"><path d="M4 2l16 11-7 1-4 7z"
      fill="#fff" stroke="#000" stroke-width="1.5" stroke-linejoin="round"/></svg>`;
    const place = (x: number, y: number) => {
      cursor.style.transform = `translate(${x - 4}px,${y - 2}px)`;
      sessionStorage.setItem("demo-cursor", `${x},${y}`);
    };
    const saved = sessionStorage.getItem("demo-cursor")?.split(",").map(Number);
    place(saved?.[0] ?? -100, saved?.[1] ?? -100);
    document.body.appendChild(cursor);
    addEventListener("mousemove", (e) => place(e.clientX, e.clientY), true);
    addEventListener("mousedown", (e) => {
      const ring = document.createElement("div");
      ring.className = "demo-ring";
      ring.style.left = `${e.clientX}px`;
      ring.style.top = `${e.clientY}px`;
      document.body.appendChild(ring);
      setTimeout(() => ring.remove(), 500);
    }, true);
  };
  if (document.readyState === "loading") addEventListener("DOMContentLoaded", install);
  else install();
}

/** A logged-in page with the recording cursor; login itself is never recorded. */
export async function openPage(browser: Browser) {
  const context = await browser.newContext({
    viewport: DESKTOP,
    deviceScaleFactor: CAPTURE_SCALE,
    locale: "tr-TR",
    timezoneId: "Europe/Istanbul",
    colorScheme: "dark",
  });
  await context.addInitScript(cursorScript);
  const page = await context.newPage();
  const problems = watchProblems(page);
  await login(page);
  return { page, problems };
}

export class Scene {
  private meta: SceneMeta;
  private startedAt = 0;
  private dir: string;

  constructor(private page: Page, name: string, private mouse = { x: 1050, y: 560 }) {
    this.dir = join(WORK_DIR, name);
    this.meta = { size: DESKTOP, duration: 0, frames: [], captions: [], zooms: [], cuts: [], marks: {} };
  }

  now() {
    return Date.now() - this.startedAt;
  }

  async start() {
    rmSync(this.dir, { recursive: true, force: true });
    mkdirSync(this.dir, { recursive: true });
    const { width, height } = this.meta.size;
    await this.page.mouse.move(this.mouse.x, this.mouse.y);
    this.startedAt = Date.now();
    await this.page.screencast.start({
      size: { width: width * CAPTURE_SCALE, height: height * CAPTURE_SCALE },
      quality: 92,
      onFrame: ({ data, timestamp }) => {
        const file = `${String(this.meta.frames.length).padStart(5, "0")}.jpg`;
        writeFileSync(join(this.dir, file), data);
        this.meta.frames.push({ file, t: Math.max(0, timestamp - this.startedAt) });
      },
    });
  }

  async stop() {
    this.meta.duration = this.now();
    await this.page.screencast.stop();
    expect(this.meta.frames.length, "frames").toBeGreaterThan(0);
    writeFileSync(join(this.dir, "meta.json"), JSON.stringify(this.meta));
  }

  pause(ms: number) {
    return this.page.waitForTimeout(ms);
  }

  caption(text: string, ms = 2400) {
    this.meta.captions.push({ text, start: this.now(), end: this.now() + ms });
  }

  mark(name: string) {
    this.meta.marks[name] = this.now();
  }

  /** Leaves [from, to] out of the video. */
  cut(from: number, to: number) {
    this.meta.cuts.push([from, to]);
  }

  /** Eases in on the middle of the target, or slides to it when already close. */
  async zoom(target: Locator, scale: number, dy = 0) {
    const box = (await target.boundingBox())!;
    this.meta.zooms.push({ t: this.now(), scale, x: box.x + box.width / 2, y: box.y + box.height / 2 + dy });
  }

  async unzoom() {
    const { width, height } = this.meta.size;
    this.meta.zooms.push({ t: this.now(), scale: 1, x: width / 2, y: height / 2 });
    await this.pause(TIMING.zoom);
  }

  async moveTo(x: number, y: number) {
    const from = this.mouse;
    const started = Date.now();
    // Fixed time, not a fixed number of steps: the screencast can slow each mouse.move down.
    for (let p = 0; p < 1; ) {
      p = Math.min(1, (Date.now() - started) / TIMING.move);
      const e = p < 0.5 ? 2 * p * p : 1 - (2 - 2 * p) ** 2 / 2;
      await this.page.mouse.move(from.x + (x - from.x) * e, from.y + (y - from.y) * e);
      await this.pause(16);
    }
    this.mouse = { x, y };
  }

  async moveAndClick(target: Locator) {
    await expect(target).toBeVisible();
    const box = (await target.boundingBox())!;
    await this.moveTo(box.x + box.width / 2, box.y + box.height / 2);
    await this.pause(TIMING.beforeClick);
    await this.page.mouse.down();
    await this.pause(80);
    await this.page.mouse.up();
  }

  async typeHuman(target: Locator, text: string) {
    await target.pressSequentially(text, { delay: TIMING.typeDelay });
  }

  /** Scrolls the chat so that the target ends just above the message box. */
  async scrollChatTo(target: Locator) {
    await target.evaluate(async (el, ms) => {
      const chat = document.querySelector(".chat-container")!;
      const inputTop = document.querySelector(".typing-textarea")!.getBoundingClientRect().top;
      const from = chat.scrollTop;
      const to = from + el.getBoundingClientRect().bottom - inputTop + 16;
      const start = performance.now();
      await new Promise<void>((done) => {
        const step = (now: number) => {
          const p = Math.min(1, (now - start) / ms);
          chat.scrollTop = from + (to - from) * (p < 0.5 ? 2 * p * p : 1 - (2 - 2 * p) ** 2 / 2);
          if (p < 1) requestAnimationFrame(step);
          else done();
        };
        requestAnimationFrame(step);
      });
    }, TIMING.scroll);
  }

  position() {
    return { ...this.mouse };
  }
}
