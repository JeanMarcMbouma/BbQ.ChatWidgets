import assert from 'node:assert/strict';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, dirname } from 'node:path';
import { randomUUID } from 'node:crypto';
import { spawn, execFileSync } from 'node:child_process';
import { once } from 'node:events';
import { setTimeout as delay } from 'node:timers/promises';
import { createServer } from 'node:net';
import { build } from 'esbuild';
import { chromium } from 'playwright';
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { StdioClientTransport } from '@modelcontextprotocol/sdk/client/stdio.js';
import { StreamableHTTPClientTransport } from '@modelcontextprotocol/sdk/client/streamableHttp.js';
import { interactionSchema } from '../dist/index.js';

const dll = fileURLToPath(
  new URL(
    '../../Sample/BbQ.ChatWidgets.Sample.Portable/bin/Release/net8.0/BbQ.ChatWidgets.Sample.Portable.dll',
    import.meta.url
  )
);
const cli = fileURLToPath(new URL('../bin/chatwidgets.mjs', import.meta.url));
const demo = { workflow: 'damaged-shipment' };
const clientInfo = { name: 'portable-test', version: '1.0.0' };
const call = (client, name, args) => client.callTool({ name, arguments: args });

async function local(t) {
  const dir = await mkdtemp(join(tmpdir(), 'chatwidgets-'));
  const env = { CHATWIDGETS_DB: join(dir, 'test.sqlite') };
  const client = new Client(clientInfo);
  t.after(async () => {
    await client.close();
    await rm(dir, { recursive: true, force: true, maxRetries: 3 });
  });
  await client.connect(new StdioClientTransport({ command: 'dotnet', args: [dll], env }));
  return { client, env };
}

async function serve(t, env) {
  const socket = createServer().listen(0, '127.0.0.1');
  await once(socket, 'listening');
  const port = socket.address().port;
  await new Promise((resolve) => socket.close(resolve));
  const origin = 'http://127.0.0.1:' + port;
  const key = randomUUID(),
    review = randomUUID();
  const headers = { Authorization: 'Bearer ' + key, 'Content-Type': 'application/json' };
  const host = spawn('dotnet', [dll, '--web'], {
    cwd: dirname(dll),
    windowsHide: true,
    env: {
      ...process.env,
      ...env,
      CHATWIDGETS_AGENT_KEY: key,
      CHATWIDGETS_REVIEW_KEY: review,
      CHATWIDGETS_PORT: String(port),
    },
    stdio: ['ignore', 'inherit', 'inherit'],
  });
  t.after(async () => {
    if (host.exitCode === null && host.signalCode === null) {
      const exited = once(host, 'exit');
      host.kill();
      await exited;
    }
  });
  for (let i = 0; i < 100; i++) {
    if (host.exitCode !== null) throw new Error('Web host exited ' + host.exitCode);
    const response = await fetch(origin + '/a2ui/missing').catch(() => null);
    if (response) {
      assert.equal(response.status, 401);
      assert.equal(
        (await fetch(origin + '/', { headers })).status,
        401,
        'agent key cannot access human review'
      );
      return { origin, headers, review };
    }
    await delay(150);
  }
  throw new Error('Web sample did not start');
}

test(
  'real SDK discovery, text fallback and a new CLI process share one workflow',
  { timeout: 30000 },
  async (t) => {
    const { client, env } = await local(t);
    const run = (...args) =>
      JSON.parse(
        execFileSync(process.execPath, [cli, '--server', dll, '--json', ...args], {
          encoding: 'utf8',
          env: { ...process.env, ...env },
        })
      );
    const doctor = run('doctor');
    assert.deepEqual(doctor.missing, []);
    assert.equal(doctor.capabilities.presentation, 'text');
    const info = run('describe', 'progressbar');
    assert.equal(info.canRender, true);
    const widget = {
      type: 'progressbar',
      label: 'Order preparation',
      action: 'display',
      value: 3,
      max: 5,
    };
    const display = await call(client, 'render_widget', { widget });
    assert.deepEqual(display.structuredContent.widget, widget);
    assert.equal(
      (await call(client, 'render_widget', { widget: { ...widget, action: 'approve' } })).isError,
      true
    );
    assert.equal(doctor.resource, 'ui://chatwidgets/interaction.html');
    const started = await call(client, 'start_workflow', demo);
    assert.match(started.content[0].text, /Request replacement/);
    const initial = interactionSchema.parse(started.structuredContent);
    assert.equal(run('preview', initial.id).revision, 1);
    const id = initial.id;
    const next = run('resume', id, '1', 'credit');
    assert.equal(next.status, 'awaiting_approval');
    assert.equal((await call(client, 'inspect_workflow', { id })).structuredContent.revision, 2);
    const denied = await call(client, 'resume_workflow', {
      id,
      revision: 2,
      action: 'approve',
      requestId: randomUUID(),
    });
    assert.equal(denied.structuredContent.code, 'approval_required');
  }
);

test(
  'AG-UI, A2UI and streamable HTTP MCP agree on revision, reject duplicate or privileged actions',
  { timeout: 30000 },
  async (t) => {
    const { client, env } = await local(t);
    const { origin, headers } = await serve(t, env);
    const agent = new Client(clientInfo);
    t.after(() => agent.close());
    await agent.connect(
      new StreamableHTTPClientTransport(new URL(origin + '/mcp'), { requestInit: { headers } })
    );
    const run = async (forwardedProps) => {
      const input = {
        threadId: 'a',
        runId: randomUUID(),
        messages: [],
        tools: [],
        state: {},
        context: [],
        forwardedProps,
      };
      const res = await fetch(origin + '/ag-ui', {
        method: 'POST',
        headers,
        body: JSON.stringify(input),
      });
      assert.equal(res.status, 200);
      return (await res.text())
        .trim()
        .split('\n\n')
        .map((line) => JSON.parse(line.slice(6)));
    };
    const events = await run(demo);
    const { id } = events.find((e) => e.type === 'STATE_SNAPSHOT').snapshot.interaction;
    assert.equal(events.at(-1).type, 'RUN_FINISHED');
    const { createSurface } = await (await fetch(origin + '/a2ui/' + id, { headers })).json();
    const { surfaceId, components } = createSurface;
    const button = components.find((c) => c.id === 'choice1');
    const submit = () =>
      fetch(origin + '/a2ui/action', {
        method: 'POST',
        headers,
        body: JSON.stringify({
          version: '1.0',
          action: {
            surfaceId,
            sourceComponentId: button.id,
            name: button.action.event.name,
            timestamp: new Date().toISOString(),
            context: {},
          },
        }),
      });
    const submitted = await submit();
    assert.equal(submitted.status, 200, await submitted.text());
    assert.equal((await submit()).status, 409);
    const record = await call(agent, 'inspect_workflow', { id });
    assert.equal(record.structuredContent.status, 'awaiting_approval');
    assert.equal(
      (await run({ id, revision: 2, action: 'approve', requestId: randomUUID() })).at(-1).type,
      'RUN_ERROR'
    );
    const cancel = await call(agent, 'resume_workflow', {
      id,
      revision: 2,
      action: 'cancel',
      requestId: randomUUID(),
    });
    assert.equal(cancel.structuredContent.status, 'cancelled');
    assert.equal((await call(client, 'inspect_workflow', { id })).structuredContent.revision, 3);
  }
);

test(
  'sandboxed MCP App hands a refund to a separate Blazor reviewer, then sees the same receipt',
  { timeout: 60000 },
  async (t) => {
    const { client, env } = await local(t);
    const { origin, review } = await serve(t, env);
    const initial = await call(client, 'start_workflow', demo);
    const { id } = initial.structuredContent;
    const {
      contents: [html],
    } = await client.readResource({ uri: 'ui://chatwidgets/interaction.html' });
    assert.doesNotMatch(html.text, /<script[^>]*\bsrc=/i);
    const {
      outputFiles: [host],
    } = await build({
      bundle: true,
      write: false,
      format: 'esm',
      stdin: {
        resolveDir: process.cwd(),
        contents: `
    import { AppBridge, PostMessageTransport } from '@modelcontextprotocol/ext-apps/app-bridge';
    const frame=document.createElement('iframe');
    frame.sandbox='allow-scripts';
    frame.src='/view';
    frame.style='width:100%;height:650px;border:0';
    document.body.append(frame);
    const bridge=new AppBridge(null,{name:'ChatWidgets test',version:'1.0.0'},{serverTools:{}});
    bridge.oninitialized=async()=>{await bridge.sendToolInput({arguments:{}});await bridge.sendToolResult(await window.initial());};
    bridge.oncalltool=params=>window.forward(params);
    await bridge.connect(new PostMessageTransport(frame.contentWindow,frame.contentWindow));`,
      },
    });
    const browser = await chromium.launch({
      executablePath: process.env.CHROMIUM_PATH || undefined,
    });
    t.after(() => browser.close());
    const page = await browser.newPage({ viewport: { width: 390, height: 700 } });
    page.setDefaultTimeout(8000);
    const calls = [],
      errors = [];
    page.on('pageerror', (e) => errors.push(e.message));
    await page.exposeFunction('initial', () => initial);
    await page.exposeFunction('forward', (params) => {
      calls.push(params);
      return client.callTool(params);
    });
    await page.route('https://test.invalid/**', (route) => {
      const path = new URL(route.request().url()).pathname;
      if (path === '/view')
        return route.fulfill({
          body: html.text,
          contentType: 'text/html;charset=utf-8',
          headers: {
            'Content-Security-Policy':
              "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'none'",
          },
        });
      if (path === '/host.js')
        return route.fulfill({ body: host.text, contentType: 'text/javascript' });
      return route.fulfill({
        body: '<!doctype html><body><script type="module" src="/host.js"></script></body>',
        contentType: 'text/html',
      });
    });
    await page.goto('https://test.invalid/');
    const view = page.frameLocator('iframe');
    await view.getByRole('button', { name: /Rehearse choices/ }).click();
    await view.getByRole('button', { name: /Return to live step/ }).click();
    assert.equal(calls.length, 0);
    await view.getByRole('radio', { name: /refund/ }).check();
    const submit = view.getByRole('button', { name: /Request .*refund/ });
    await submit.click();
    assert.equal(calls.length, 0);
    await view.getByLabel('Refund reason').fill('Broken shade');
    await submit.click();
    await view.getByText(/Human approval required/).waitFor();
    assert.equal(await view.getByRole('button', { name: /Approve simulated refund/ }).count(), 0);
    assert.equal(calls.length, 1);

    const human = await browser.newPage({
      httpCredentials: { username: 'reviewer', password: review },
    });
    human.setDefaultTimeout(10000);
    human.on('pageerror', (e) => errors.push(e.message));
    await human.goto(origin + '/review/' + id);
    await human.getByText(/Broken shade/).waitFor();
    await human.getByRole('button', { name: /Approve simulated refund/ }).click();
    const receipt = await human.locator('.receipt code').innerText();
    await view.getByRole('button', { name: 'Refresh status' }).click();
    await view.getByText('Receipt ' + receipt).waitFor();
    assert.deepEqual(
      calls.map((c) => c.name),
      ['resume_workflow', 'inspect_workflow']
    );
    assert.deepEqual(errors, []);
  }
);
