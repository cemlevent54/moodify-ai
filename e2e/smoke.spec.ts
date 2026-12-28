import { expect, test, type Page } from "@playwright/test";
import { deleteOwnChats, login, ui, watchProblems } from "./app";

// One login for the whole file: the app allows 5 per minute.
test.describe.configure({ mode: "serial" });

let page: Page;
let problems: string[];

test.beforeAll(async ({ browser }) => {
  page = await browser.newPage();
  problems = watchProblems(page);
  await login(page);
  await deleteOwnChats(page);
});

test.beforeEach(() => page.goto("/chat"));
// Same list for every test: nothing leaves the machine and nothing fails on the way.
test.afterEach(() => expect(problems).toEqual([]));
test.afterAll(async () => {
  await deleteOwnChats(page);
  await page.close();
});

async function say(text: string) {
  const { input, send } = ui(page);
  await input.fill(text);
  await send.click();
}

test("mood badge to playlist, follow-up, player and removal", async () => {
  const { reply, card, panel, songs } = ui(page);

  await page.getByRole("button", { name: "Derin Odaklanma" }).click();
  // Streaming: the first words are on screen before the list is complete.
  await expect(reply).toContainText("Deniz", { timeout: 15_000 });
  expect(await reply.innerText()).not.toContain("seansı huzurla kapatır");
  await expect(reply).toContainText("seansı huzurla kapatır");

  await card.getByRole("button", { name: "Spotify'a Kaydet" }).click();
  await expect(card.locator(".status.found")).toHaveCount(5);
  await expect(card.locator(".status.not-found")).toHaveText("Bulunamadı");
  await card.getByRole("button", { name: "Oluştur ve Kaydet" }).click();
  await expect(card).toContainText("Liste Başarıyla Oluşturuldu");
  const cover = card.locator(".demo-cover");
  await expect.poll(() => cover.evaluate((img: HTMLImageElement) => img.naturalWidth)).toBe(500);
  await expect(songs).toHaveCount(5);

  await card.getByRole("button", { name: "Sohbete Devam Et" }).click();
  await say("Biraz daha enerjik olsun, listeye 3 şarkı daha ekle.");
  await expect(songs).toHaveCount(8);
  await expect(card).toContainText("Spotify'a Kaydedildi");

  await songs.nth(1).click();
  const player = panel.locator(".web-player");
  await expect(player.locator("[data-track-name]")).toHaveText("Says");
  await expect(player.locator("[data-track-artist]")).toHaveText("Nils Frahm");
  await expect(player.locator("[data-track-art]")).toBeVisible();
  await expect(player.locator(".demo-player-time")).toHaveText(/0:0[2-9]8:18/);
  await player.locator('[data-action="next"]').click();
  await expect(player.locator("[data-track-name]")).toHaveText("Near Light");
  await player.locator('[data-action="play"]').click();
  await expect(player.locator("[data-play-icon]")).toHaveText("play_arrow");

  await songs.nth(0).hover();
  await songs.nth(0).locator(".web-player-tracklist-remove").click();
  await page.getByRole("button", { name: "Evet, kaldır" }).click();
  await expect(songs).toHaveCount(7);
  await expect(player.locator(".demo-player-time")).toContainText("3:29"); // still on the same song

  await panel.getByRole("link", { name: "Spotify'da Aç" }).click();
  await expect(page.getByText("Demo modunda Spotify açılmaz")).toBeVisible();

  // The list lives on the server, so it survives a reload.
  await page.reload();
  await page.locator("#panel-toggle-btn").click();
  await expect(songs).toHaveCount(7);
});

test("Yeniden Dene gives other songs", async () => {
  const { reply, card } = ui(page);
  await page.getByRole("button", { name: "Enerji Patlaması" }).click();
  await expect(card).toContainText("Tam Gaz");
  await page.locator(".msg-action", { hasText: "Yeniden Dene" }).click();
  await expect(card).toContainText("Yeniden Şarj");
  await expect(reply).not.toContainText("One More Time");
});

test("a message without a mood gets a question, not a list", async () => {
  const { reply, card } = ui(page);
  await say("Merhaba!");
  await expect(reply).toContainText("nasıl hissediyorsun");
  await expect(reply).toContainText("odaklanman mı gerekiyor?");
  await expect(card).toHaveCount(0);
});

test("Settings shows the demo account and connecting stays local", async () => {
  await page.goto("/settings");
  await expect(page.locator("#spotify-username")).toHaveText("Deniz (demo)");
  await page.locator("#btn-connect-spotify").click();
  await page.waitForURL(/spotify_connected/);
  await expect(page.locator("#spotify-username")).toHaveText("Deniz (demo)");
});
