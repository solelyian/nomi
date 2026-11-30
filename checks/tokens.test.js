import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import test from "node:test";

const script = new URL("../design/tokens/build.py", import.meta.url);

test("design tokens are generated, match App.xaml and the demo, and pass WCAG and APCA", () => {
  const run = (python) =>
    spawnSync(python, [script.pathname.replace(/^\/(\w:)/, "$1"), "--check"], {
      encoding: "utf8",
    });
  let result = run("python3");
  if (result.error) result = run("python");
  assert.ifError(result.error);
  assert.equal(result.status, 0, result.stdout + result.stderr);
});
