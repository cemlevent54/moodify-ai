/**
 * Script of the demo video, not a test. Frames go to demo/.work/, demo/build.mts edits them.
 * ask, hero, follow-up and panel are one conversation, so they are recorded together.
 */
import { join } from "node:path";
import { expect, test, type Page } from "@playwright/test";
import { deleteOwnChats, ui } from "./app";
import { MESSAGES } from "./demo/constants";
import { openPage, Scene, WORK_DIR } from "./demo/recorder";

/** Shows what the app read from the reply. The values come from the card on screen. */
async function showIntent(page: Page) {
  await page.evaluate(() => {
    const cards = document.querySelectorAll<HTMLElement>(".chat.incoming[data-action-data]");
    const action = JSON.parse(decodeURIComponent(cards[cards.length - 1].dataset.actionData!));
    const line = (key: string, value: string) => `  <span style="color:#9cdcfe">"${key}"</span>: <span style="color:#1ed760">${value}</span>`;
    const box = document.createElement("pre");
    box.id = "demo-intent";
    box.style.cssText = `position:fixed;left:50%;top:50%;transform:translate(-50%,-50%);margin:0;padding:26px 32px;z-index:99999;
      border-radius:16px;border:1px solid #1db954;background:#0b0b0bf5;color:#ddd;box-shadow:0 0 0 2000px #0009;
      font:600 19px/1.65 ui-monospace,"DejaVu Sans Mono",Consolas,monospace`;
    box.innerHTML = ["{", line("intent", '"create_playlist"') + ",", line("playlist_name", `"${action.playlistName}"`) + ",",
      line("songs", `["${action.songs[0]}", … +${action.songs.length - 1}]`) + ",", line("mood_theme", `"${action.mood_theme}"`), "}"].join("\n");
    document.body.appendChild(box);
    box.animate([{ opacity: 0 }, { opacity: 1 }], 250);
  });
}

test("chat", async ({ browser }) => {
  const { page, problems } = await openPage(browser);
  const { input, send, reply, card, panel, songs } = ui(page);
  await deleteOwnChats(page);
  await page.goto("/chat");
  await expect(page.locator(".mood-badge").first()).toBeVisible();

  const ask = new Scene(page, "ask");
  await ask.start();
  await ask.moveAndClick(input);
  await ask.typeHuman(input, MESSAGES.focus);
  await ask.moveAndClick(send);
  ask.caption("Answers stream in real time");
  await expect(card).toBeVisible();
  await ask.pause(900);
  await ask.stop();

  const hero = new Scene(page, "hero", ask.position());
  await hero.start();
  const save = card.getByRole("button", { name: "Spotify'a Kaydet" });
  await hero.zoom(card, 1.35);
  await hero.pause(300);
  await hero.moveAndClick(save);
  await expect(card.locator(".status.not-found")).toBeVisible();
  await hero.zoom(card, 1);
  await hero.scrollChatTo(card);
  await hero.zoom(card, 1.35);
  hero.caption("Matched on Spotify, song by song", 2000);
  await hero.pause(1900);
  await showIntent(page);
  hero.caption("The reply becomes an action", 2200);
  await hero.pause(2100);
  await page.locator("#demo-intent").evaluate((el) => el.remove());
  await hero.moveAndClick(card.getByRole("button", { name: "Oluştur ve Kaydet" }));
  await expect(card).toContainText("Liste Başarıyla Oluşturuldu");
  await expect(songs).toHaveCount(5);
  await hero.unzoom();
  await hero.scrollChatTo(card);
  hero.caption("Saved, with a generated cover", 2100);
  await hero.pause(2100);
  await hero.stop();

  await expect(page.locator(".snackbar-toast")).toHaveCount(0);
  const followUp = new Scene(page, "follow-up", hero.position());
  await followUp.start();
  await followUp.moveAndClick(card.getByRole("button", { name: "Sohbete Devam Et" }));
  await followUp.moveAndClick(input);
  await followUp.typeHuman(input, MESSAGES.followUp);
  await followUp.moveAndClick(send);
  followUp.caption("Remembers the chat, acts on “add”", 2500);
  await expect(songs).toHaveCount(8);
  // The list has its own scroll bar; the new songs are at its end.
  await panel.locator("[data-panel-tracklist]").evaluate((el) => el.scrollTo({ top: el.scrollHeight, behavior: "smooth" }));
  await followUp.pause(1800);
  await followUp.stop();

  const play = new Scene(page, "panel", followUp.position());
  await play.start();
  await play.zoom(panel.locator(".panel-main-playlist-card"), 1.35);
  play.caption("Play and edit without leaving", 2500);
  await play.moveAndClick(songs.nth(5));
  await expect(panel.locator("[data-track-name]")).toHaveText("Cirrus");
  await play.pause(2300);
  await play.moveAndClick(panel.locator('[data-action="next"]'));
  await play.pause(1300);
  const last = songs.nth(7);
  await play.moveTo(1150, (await last.boundingBox())!.y + 18);
  await play.moveAndClick(last.locator(".web-player-tracklist-remove"));
  await play.unzoom();
  await play.pause(500);
  await play.moveAndClick(page.getByRole("button", { name: "Evet, kaldır" }));
  await expect(songs).toHaveCount(7);
  await play.pause(1100);
  await play.stop();
  expect(problems).toEqual([]);
});

test("retry", async ({ browser }) => {
  const { page, problems } = await openPage(browser);
  const { input, card, reply } = ui(page);
  await deleteOwnChats(page);
  await page.goto("/chat");
  await page.getByRole("button", { name: "Enerji Patlaması" }).click();
  await expect(card).toContainText("Tam Gaz");
  await page.waitForTimeout(900);

  const retry = new Scene(page, "retry");
  await retry.start();
  retry.caption("Not quite right? Try again.");
  await retry.moveTo(620, 300);
  await retry.pause(700);
  await retry.moveAndClick(page.locator(".msg-action", { hasText: "Yeniden Dene" }));
  await expect(card).toContainText("Yeniden Şarj");
  await retry.scrollChatTo(card);
  await retry.pause(1900);
  await retry.stop();
  await expect(reply).not.toContainText("One More Time");

  // Still picture for the hook and the poster: an auto-saved list, whose cover follows the mood.
  await deleteOwnChats(page);
  await page.goto("/chat");
  await input.fill(MESSAGES.hook);
  await input.press("Enter");
  await expect(card).toContainText("Spotify'a Kaydedildi");
  await expect(page.locator("#playlist-panel .web-player-tracklist-item")).toHaveCount(5);
  await page.locator("#playlist-panel .web-player-tracklist-item").first().click();
  await page.mouse.move(-50, -50);
  await page.waitForTimeout(2500);
  await page.screenshot({ path: join(WORK_DIR, "hook.png"), style: "#demo-cursor{display:none}" });
  expect(problems).toEqual([]);
});
