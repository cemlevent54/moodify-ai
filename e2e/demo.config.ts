import { defineConfig } from "@playwright/test";
import { BASE_URL, launchOptions } from "./app";

/** Demo recording (`npm run record`); the smoke test does not include it. */
export default defineConfig({
  testMatch: "demo.spec.ts",
  outputDir: "demo/.results",
  workers: 1,
  timeout: 120_000,
  expect: { timeout: 20_000 },
  reporter: [["list"]],
  use: {
    baseURL: BASE_URL,
    trace: "off",
    actionTimeout: 20_000,
    launchOptions: { ...launchOptions, args: ["--lang=tr-TR", "--hide-scrollbars", "--force-device-scale-factor=2"] },
  },
});
