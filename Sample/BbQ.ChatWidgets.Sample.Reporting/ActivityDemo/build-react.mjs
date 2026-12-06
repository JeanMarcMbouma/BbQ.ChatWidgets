// Build the sample with the repository's locked React toolchain.
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';
import { mkdir, writeFile } from 'node:fs/promises';
const path = relative => fileURLToPath(new URL(relative, import.meta.url));
const require = createRequire(path('../../../js-react/package.json'));
const out = path('../wwwroot/activity/react/');
await mkdir(out, { recursive: true });
await require('esbuild').build({
  entryPoints: [path('react.tsx')], outfile: out + 'orders.js', bundle: true, minify: true,
  nodePaths: [path('../../../js-react/node_modules')],
  alias: { '@bbq-chat/widgets-react': path('../../../js-react/dist/index.js') },
  define: { 'process.env.NODE_ENV': '"production"' },
});
await writeFile(out + 'index.html', '<!doctype html><html lang="en"><meta charset="utf-8"><link rel="stylesheet" href="/fulfillment.css"><title>Live order reporting</title><div id="orders"></div><script src="./orders.js"></script></html>');
