import { build } from 'esbuild';
import { mkdir, writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';

const { outputFiles } = await build({
  entryPoints: ['view.tsx'],
  absWorkingDir: fileURLToPath(new URL('.', import.meta.url)),
  nodePaths: [fileURLToPath(new URL('node_modules/', import.meta.url))],
  bundle: true,
  minify: true,
  format: 'iife',
  jsx: 'automatic',
  write: false,
  define: { 'process.env.NODE_ENV': '"production"' },
});
const dist = new URL('dist/', import.meta.url);
await mkdir(dist, { recursive: true });
const script = outputFiles[0].text.replace(/<\/script/gi, '<\\/script');
await writeFile(new URL('refund.html', dist), `<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>ChatWidgets refund approval</title>
<style>body{font-family:system-ui,sans-serif; margin:0; padding:12px} p{margin:0 0 8px}</style>
</head><body><div id="root"></div><script>${script}</script></body></html>`);
