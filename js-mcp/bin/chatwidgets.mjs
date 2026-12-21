#!/usr/bin/env node
import { parseArgs } from 'node:util';
import { resolve } from 'node:path';
import { randomUUID } from 'node:crypto';
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { StdioClientTransport } from '@modelcontextprotocol/sdk/client/stdio.js';
import { StreamableHTTPClientTransport } from '@modelcontextprotocol/sdk/client/streamableHttp.js';

const usage = `chatwidgets (--server <dotnet-server.dll> | --url <mcp-url>) [--json] <command>

  doctor                         verify installed tools and resource metadata
  widgets | describe <type>      discover the registered catalogue
  workflows | start <workflow>   list workflows or start a new interaction
  inspect <id> | preview <id>    read current state or rehearse outcomes
  resume <id> <revision> <action> [--answer-stdin] [--request-id <id>]

For stdio use CHATWIDGETS_DB. HTTP uses CHATWIDGETS_AGENT_KEY.
Resume requires an ordinary choice. A reviewer must approve in the trusted UI.`;

async function main() {
  const {
    values,
    positionals: [command, ...args],
  } = parseArgs({
    allowPositionals: true,
    options: {
      server: { type: 'string' },
      url: { type: 'string' },
      json: { type: 'boolean' },
      'answer-stdin': { type: 'boolean' },
      'request-id': { type: 'string' },
      help: { type: 'boolean' },
    },
  });
  if (!command || values.help) return console.log(usage);
  if (!!values.server === !!values.url) throw new Error(usage);
  const commands = {
    widgets: ['list_widgets', 0],
    describe: ['describe_widget', 1],
    doctor: [null, 0],
    workflows: ['list_workflows', 0],
    start: ['start_workflow', 1],
    inspect: ['inspect_workflow', 1],
    preview: ['preview_outcomes', 1],
    resume: ['resume_workflow', 3],
  };
  if (!Object.hasOwn(commands, command) || args.length !== commands[command][1])
    throw new Error(usage);
  const [id, rev, action] = args;
  let input = {};
  if (command === 'start') input = { workflow: id };
  if (command === 'describe') input = { type: id };
  if (command === 'inspect' || command === 'preview') input = { id };
  if (command === 'resume') {
    const revision = Number(rev);
    if (!Number.isSafeInteger(revision) || revision < 1 || !action) throw new Error(usage);
    input = { id, revision, action, requestId: values['request-id'] ?? randomUUID() };
    if (values['answer-stdin']) {
      const { readFileSync } = await import('node:fs');
      input.answer = readFileSync(0, 'utf8').trim();
    }
    console.error('Request ID for an identical retry:', input.requestId);
  }

  const transport = values.server
    ? new StdioClientTransport({
        command: 'dotnet',
        args: [resolve(values.server)],
        env: process.env.CHATWIDGETS_DB ? { CHATWIDGETS_DB: process.env.CHATWIDGETS_DB } : {},
      })
    : http(new URL(values.url));
  const client = new Client({ name: 'chatwidgets-cli', version: '1.5.0-preview.1' });
  try {
    await client.connect(transport);
    if (command === 'doctor') {
      const { tools } = await client.listTools();
      const missing = [...Object.values(commands).map(([name]) => name), 'render_widget'].filter(
        (name) => name && !tools.some((tool) => tool.name === name)
      );
      const resource = tools.find((tool) => tool.name === 'start_workflow')?._meta?.ui?.resourceUri;
      if (resource) {
        const { contents } = await client.readResource({ uri: resource });
        if (!contents[0]?.mimeType?.startsWith('text/html;profile=mcp-app'))
          throw new Error('Invalid MCP App resource');
      }
      const availability = missing.length
        ? undefined
        : await client.callTool({ name: 'list_workflows', arguments: {} });
      console.log(
        JSON.stringify(
          {
            tools: tools.map((t) => t.name),
            missing,
            resource: resource ?? null,
            capabilities: availability?.structuredContent?.capabilities,
          },
          null,
          2
        )
      );
      if (missing.length || availability?.isError || !availability?.structuredContent?.capabilities)
        process.exitCode = 1;
      return;
    }
    const result = await client.callTool({ name: commands[command][0], arguments: input });
    if (result.isError) process.exitCode = 1;
    console.log(
      values.json
        ? JSON.stringify(result.structuredContent ?? result, null, 2)
        : result.content
            .filter((part) => part.type === 'text')
            .map((part) => part.text)
            .join('\n')
    );
  } finally {
    await client.close();
  }
}

function http(url) {
  const key = process.env.CHATWIDGETS_AGENT_KEY;
  if (
    !key ||
    url.username ||
    url.password ||
    (url.protocol !== 'https:' && !(url.protocol === 'http:' && url.hostname === '127.0.0.1'))
  ) {
    throw new Error('Supply CHATWIDGETS_AGENT_KEY and an HTTPS or loopback MCP URL.');
  }
  return new StreamableHTTPClientTransport(url, {
    requestInit: { headers: { Authorization: 'Bearer ' + key }, redirect: 'error' },
  });
}

main().catch((error) => {
  console.error(error.message);
  process.exitCode = 1;
});
