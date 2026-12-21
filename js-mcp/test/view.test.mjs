import { test } from 'node:test';
import assert from 'node:assert/strict';
import { chromium } from 'playwright';
import { build } from 'esbuild';

test('read-only hosts, stale updates, fallback text and passive cards', async (t) => {
  const {
    outputFiles: [script],
  } = await build({
    entryPoints: ['src/index.ts'],
    bundle: true,
    write: false,
    globalName: 'ChatWidgets',
    format: 'iife',
  });
  const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH || undefined });
  t.after(() => browser.close());
  const page = await browser.newPage();
  await page.setContent('<main></main>');
  await page.addScriptTag({ content: script.text });
  await page.evaluate(() => {
    window.view = ChatWidgets.createInteractionView(document.querySelector('main'));
  });
  const show = (result) => page.evaluate((value) => window.view.show(value), result);
  const snapshot = {
    schemaVersion: '1.0',
    id: 'test',
    revision: 2,
    status: 'active',
    step: {
      id: 'test',
      title: 'Read only',
      content: 'Choose a resolution',
      stepNumber: 1,
      choices: [{ label: 'Cancel', action: 'cancel' }],
    },
  };
  await show({ structuredContent: snapshot });
  assert.match(await page.innerText('main'), /Read-only host/);
  assert.equal(await page.getByRole('button').count(), 0);
  await show({
    structuredContent: {
      ...snapshot,
      revision: 1,
      step: { ...snapshot.step, content: 'Stale content' },
    },
  });
  assert.doesNotMatch(await page.innerText('main'), /Stale content/);
  await show({
    structuredContent: { ...snapshot, schemaVersion: '2.0' },
    content: [{ type: 'text', text: 'View in another client' }],
  });
  assert.equal(await page.innerText('main'), 'View in another client');
  await show({
    structuredContent: {
      widget: {
        type: 'card',
        action: 'display',
        label: 'Summary',
        title: '<img src="/never">',
        description: 'Display as text',
      },
    },
  });
  assert.equal(await page.locator('main img').count(), 0);
  assert.equal(await page.innerText('h2'), '<img src="/never">');
  await show({
    structuredContent: {
      widget: { type: 'progressbar', action: 'display', label: 'Orders', value: 2, max: 5 },
    },
  });
  assert.equal(await page.getByRole('progressbar').getAttribute('value'), '2');
});
