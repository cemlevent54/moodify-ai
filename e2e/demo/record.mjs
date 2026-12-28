// `npm run record`: records the scenes, then builds and checks the media.
// Arguments go to Playwright, e.g. `npm run record -- -g retry`.
import { spawnSync } from "node:child_process";

const run = (args) => {
  const { status } = spawnSync(process.execPath, args, { stdio: "inherit" });
  if (status !== 0) process.exit(status ?? 1);
};
run(["node_modules/@playwright/test/cli.js", "test", "-c", "demo.config.ts", ...process.argv.slice(2)]);
run(["--no-warnings", "--experimental-strip-types", "demo/build.mts"]);
