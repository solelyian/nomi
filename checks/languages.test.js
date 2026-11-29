import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import test from "node:test";

const codes = [
  "es",
  "es-419",
  "de",
  "it",
  "pt-PT",
  "pt-BR",
  "zh-Hans",
  "zh-Hant",
  "ko",
  "ja",
  "fi",
  "nb",
  "ar",
];
const load = async (code) =>
  JSON.parse(
    await readFile(new URL(`../content/${code}.json`, import.meta.url), "utf8"),
  );
const en = await load("en");
const placeholders = (text) => (text.match(/\{\d\}/g) ?? []).sort();

for (const code of codes) {
  test(`${code} catalog matches the English keys, placeholders, actions and contexts`, async () => {
    const catalog = await load(code);
    assert.ok(catalog.locale);
    assert.deepEqual(Object.keys(catalog.labels), Object.keys(en.labels));
    for (const [key, value] of Object.entries(catalog.labels)) {
      assert.ok(value.trim().length > 0, key);
      assert.deepEqual(placeholders(value), placeholders(en.labels[key]), key);
    }
    assert.deepEqual(
      catalog.actions.map((a) => a.id),
      en.actions.map((a) => a.id),
    );
    assert.deepEqual(
      catalog.contexts.map((c) => [c.id, c.action]),
      en.contexts.map((c) => [c.id, c.action]),
    );
    for (const action of catalog.actions) {
      assert.ok(
        action.title && action.description && action.prompt && action.summary,
      );
      assert.equal(action.steps.length, 3);
    }
  });
}
