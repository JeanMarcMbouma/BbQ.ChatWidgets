import assert from 'node:assert/strict';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { build } from 'esbuild';
import { chromium } from 'playwright';
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { StdioClientTransport } from '@modelcontextprotocol/sdk/client/stdio.js';

const uri = 'ui://chatwidgets/refund.html';

async function withClient(t) {
  const client = new Client({ name: 'refund-test-host', version: '1.0.0' });
  await client.connect(new StdioClientTransport({
    command: process.execPath, args: [fileURLToPath(new URL('../server.mjs', import.meta.url))],
  }));
  t.after(() => client.close());
  return client;
}

const open = (client) => client.callTool({ name: 'refund_demo_review', arguments: {} });
const choose = (client, snapshot, action, answer) => client.callTool({
  name: 'refund_demo_decide',
  arguments: { reviewId: snapshot.step.id, revision: snapshot.revision, action, answer },
});

test('The stdio server serves the app and gives text clients a useful result', async (t) => {
  const client = await withClient(t);
  const { tools } = await client.listTools();
  const inspect = tools.find(({name}) => name === 'refund_demo_review');
  const decide = tools.find(({name}) => name === 'refund_demo_decide');
  assert.equal(inspect._meta.ui.resourceUri, uri);
  assert.deepEqual(decide._meta.ui.visibility, ['app']);
  const { contents: [html] } = await client.readResource({ uri });
  assert.equal(html.mimeType, 'text/html;profile=mcp-app');
  assert.match(html.text, /<title>ChatWidgets refund approval/);
  assert.doesNotMatch(html.text, /<script[^>]*\bsrc=/i);
  assert.match((await open(client)).content[0].text, /£48\.00.*MCP Apps-capable client/);
});

test('Server validates step, reason, stale actions and duplicate approval', async (t) => {
  const client = await withClient(t);
  const initial = (await open(client)).structuredContent;
  assert.equal((await choose(client, initial, 'approve', 'Duplicate')).isError, true);
  const review = (await choose(client, initial, 'review')).structuredContent;
  assert.equal((await choose(client, initial, 'keep')).isError, true);
  assert.equal((await choose(client, review, 'approve', '  ')).isError, true);
  const approved = await choose(client, review, 'approve', 'Ordered twice');
  assert.match(approved.content[0].text, /approved\. No money moved/);
  assert.equal((await choose(client, review, 'approve', 'Ordered twice')).isError, true);
  const secondReview = (await open(client)).structuredContent;
  assert.notEqual(initial.step.id, secondReview.step.id);
  assert.match((await choose(client, secondReview, 'keep')).content[0].text, /Order kept/);
});

test('ChatWidgets runs in a sandbox through the official MCP Apps bridge', { timeout: 30000 }, async (t) => {
  const client = await withClient(t);
  const initial = await open(client);
  const { contents: [appResource] } = await client.readResource({ uri });
  const { outputFiles: [hostScript] } = await build({
    stdin: { contents: `
      import { AppBridge, PostMessageTransport } from '@modelcontextprotocol/ext-apps/app-bridge';
      const frame = document.createElement('iframe');
      frame.sandbox = 'allow-scripts';
      frame.style = 'width:100%;height:420px;border:0';
      frame.src = '/view';
      document.body.append(frame);
      const bridge = new AppBridge(null, { name: 'Local test host', version: '1.0.0' }, {});
      bridge.oninitialized = async () => {
        await bridge.sendToolInput({ arguments: {} });
        await bridge.sendToolResult(await window.getInitialResult());
      };
      bridge.oncalltool = (params) => window.forwardToServer(params);
      await bridge.connect(new PostMessageTransport(frame.contentWindow, frame.contentWindow));
    `, resolveDir: process.cwd() },
    bundle: true, format: 'esm', write: false,
  });
  const browser = await chromium.launch({ executablePath: process.env.CHROMIUM_PATH || undefined });
  t.after(() => browser.close());
  const page = await browser.newPage({ viewport: { width: 390, height: 600 } });
  const errors = [], calls = [];
  page.on('pageerror', (error) => errors.push(error.message));
  await page.exposeFunction('getInitialResult', () => initial);
  await page.exposeFunction('forwardToServer', (params) => {
    calls.push(params);
    return client.callTool(params);
  });
  const pages = {
    '/': { contentType: 'text/html', body: '<!doctype html><body><script type="module" src="/host.js"></script></body>' },
    '/host.js': { contentType: 'text/javascript', body: hostScript.text },
    '/view': {
      contentType: 'text/html; charset=utf-8',
      headers: { 'Content-Security-Policy': "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'none'" },
      body: appResource.text,
    },
  };
  await page.route('https://mcp-test.invalid/**', (route) =>
    route.fulfill(pages[new URL(route.request().url()).pathname] ?? { status: 404 }));
  await page.goto('https://mcp-test.invalid/', { timeout: 7000 });
  const view = page.frameLocator('iframe');
  await view.getByRole('button', { name: 'Review refund' }).click({ timeout: 7000 });
  const confirm = view.getByRole('button', { name: 'Confirm demo cancellation' });
  await confirm.click();
  assert.equal(calls.length, 1, 'empty reason must not cross the bridge');
  await view.getByRole('alert').getByText('Enter a value to continue.').waitFor({ timeout: 3000 });
  await view.getByLabel('Cancellation reason').fill('Ordered twice');
  await view.getByLabel('Cancellation reason').press('Enter');
  await view.getByText('Demo cancellation and refund approved. No money moved.').waitFor({ timeout: 5000 });
  assert.deepEqual(calls.map((call) => [call.name, call.arguments.action]), [
    ['refund_demo_decide', 'review'], ['refund_demo_decide', 'approve'],
  ]);
  assert.deepEqual(errors, []);
  if (process.env.DEMO_SCREENSHOT) await page.screenshot({ path: process.env.DEMO_SCREENSHOT });
});
