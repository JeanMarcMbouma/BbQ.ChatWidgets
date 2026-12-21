import { build } from 'esbuild';
import { writeFile } from 'node:fs/promises';
const {
  outputFiles: [bundle],
} = await build({
  entryPoints: ['src/app.ts'],
  bundle: true,
  write: false,
  format: 'iife',
  minify: true,
  target: 'es2022',
});
const script = bundle.text.replace(/<\/script/gi, '<\\/script');
await writeFile(
  'dist/interaction.html',
  `<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>ChatWidgets interaction</title><style>
body{margin:0;color:var(--color-text-primary,CanvasText);font:1rem/1.45 system-ui,sans-serif}
main{padding:12px;overflow-wrap:anywhere}main>div:first-child{color:var(--color-text-secondary,inherit);font-size:.85rem}
button{font:inherit;background:transparent;border:1px solid currentColor;color:inherit;border-radius:.5rem;padding:.5rem .8rem;cursor:pointer}
p:empty{display:none}progress{accent-color:var(--color-accent,#20644f)}
</style></head><body><main id="root">Waiting for the tool result…</main><script>${script}</script></body></html>`
);
