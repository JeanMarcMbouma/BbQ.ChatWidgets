import assert from 'node:assert/strict';
import { readFile, readdir, writeFile } from 'node:fs/promises';
import { join, resolve } from 'node:path';

const site = resolve(process.argv[2] ?? '_site');
const read = (path) => readFile(join(site, path), 'utf8');
const js = JSON.parse(await readFile(new URL('../js/package.json', import.meta.url), 'utf8'));

const dotnetType = 'BbQ.ChatWidgets.Workflows.DecisionWorkflow.html';
const routeType = 'BbQ.ChatWidgets.Workflows.DecisionRoute.html';
const generatedIndex = await read('api/toc.html');
assert.ok(generatedIndex.includes('BbQ.ChatWidgets.Workflows.html'), 'Missing workflows from the generated .NET index');
assert.ok((await read('api/' + dotnetType)).includes('TryAdvance'), 'Missing workflow methods from the generated .NET reference');
assert.ok((await read('api/' + routeType)).includes('AcceptsPayload'), 'Missing payload gate from the generated .NET reference');
assert.ok((await read('js/index.html')).includes(`v${js.version}`), 'TypeDoc does not match the core package version');
assert.ok((await read('js/functions/renderWorkflowWizard.html')).includes('renderWorkflowWizard'), 'Missing JavaScript wizard API page');

// Previous builds generated class and namespace pages at the site root.
// Preserve existing links, including fragments, without publishing a second API copy.
let redirects = 0;
for (const name of await readdir(join(site, 'api'))) {
  if (!/^BbQ\.ChatWidgets[\w.-]*\.html$/.test(name)) continue;
  const target = 'api/' + name;
  const html = [
    '<!doctype html><html lang="en"><meta charset="utf-8">',
    '<title>ChatWidgets API reference moved</title>',
    `<link rel="canonical" href="${target}">`,
    `<script>location.replace(${JSON.stringify(target)} + location.search + location.hash)</script>`,
    `<p><a href="${target}">Open the current API reference</a>.</p></html>\n`,
  ].join('\n');
  await writeFile(join(site, name), html, { flag: 'wx' });
  redirects++;
}
assert.ok(redirects > 0, 'No API pages were generated under /api/');
console.log(`Verified current .NET and JavaScript API docs; preserved ${redirects} earlier URLs.`);
