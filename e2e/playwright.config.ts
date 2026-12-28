import { defineConfig } from "@playwright/test";
import { BASE_URL, launchOptions } from "./app";

/** Smoke test (`npm run smoke`) against a running app in demo mode. */
export default defineConfig({
  testMatch: "smoke.spec.ts",
  workers: 1,
  timeout: 45_000,
  expect: { timeout: 15_000 },
  reporter: [["list"]],
  use: { baseURL: BASE_URL, locale: "tr-TR", viewport: { width: 1280, height: 800 }, trace: "off", actionTimeout: 10_000, launchOptions },
});
