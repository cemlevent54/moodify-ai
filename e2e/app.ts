/** Shared by the smoke test and the recording: address, demo login and helpers. */
import { expect, type Page } from "@playwright/test";

export const BASE_URL = process.env.E2E_BASE_URL ?? "http://localhost:53372";
export const LOGIN = { user: "demo@example.com", password: "demo12345" }; // public, from demo/seed.sql

export const launchOptions = { executablePath: process.env.PLAYWRIGHT_CHROMIUM_PATH || undefined };

/** Collects everything the demo must not do: requests to other hosts, failed calls, script errors. */
export function watchProblems(page: Page) {
  const problems: string[] = [];
  const host = new URL(BASE_URL).host;
  page.on("request", (r) => {
    const url = new URL(r.url());
    if (/^(https?|wss?):$/.test(url.protocol) && url.host !== host) problems.push(`external request: ${r.url()}`);
  });
  page.on("response", (r) => {
    // Settings.aspx points its hidden avatar at a file that has never been in the repository.
    if (r.status() >= 400 && !r.url().endsWith("/assets/default-avatar.png")) problems.push(`${r.status()} ${r.url()}`);
  });
  page.on("pageerror", (e) => problems.push(`script error: ${e.message}`));
  return problems;
}

export async function login(page: Page) {
  await page.goto("/login");
  // Clicking before the flag is there would mean testing against real Spotify and a real model.
  await expect(page.locator("html"), "the app must run with DEMO_MODE=true").toHaveAttribute("data-demo-mode", "true");
  await page.locator("#txtUsername").fill(LOGIN.user);
  await page.locator("#txtPassword").fill(LOGIN.password);
  await page.locator("#btnLogin").click();
  await page.waitForURL(/\/chat/);
  await expect(page.locator(".mood-badge").first()).toBeVisible();
}

/** Deletes the chats made by earlier runs; the seeded ones have fixed ids that start with "de300000". */
export async function deleteOwnChats(page: Page) {
  await page.evaluate(async () => {
    const auth = JSON.parse(localStorage.getItem("moodify_auth")!);
    const headers = { Authorization: `Bearer ${auth.accessToken}`, "Content-Type": "application/json" };
    const chats = (await (await fetch("/api/chat/sessions", { headers })).json()).data;
    for (const chat of chats) {
      const sessionId = chat.sessionId ?? chat.SessionId ?? chat.id ?? chat.Id;
      if (String(sessionId).startsWith("de300000")) continue;
      await fetch("/api/chat/delete", { method: "POST", headers, body: JSON.stringify({ sessionId }) });
    }
  });
}

export const ui = (page: Page) => ({
  input: page.locator("#chat-input"),
  send: page.locator("#send-btn"),
  reply: page.locator(".chat.incoming .message-text").last(),
  card: page.locator(".chat.incoming .ai-action-card").last(),
  panel: page.locator("#playlist-panel"),
  songs: page.locator("#playlist-panel .web-player-tracklist-item"),
});
