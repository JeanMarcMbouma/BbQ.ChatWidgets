import { build } from 'esbuild';
import { mkdir, readFile, writeFile } from 'node:fs/promises';

const { outputFiles } = await build({
  entryPoints: ['examples/rehearsal.ts'],
  bundle: true,
  minify: true,
  target: 'es2020',
  write: false,
});
const page = await readFile('examples/rehearsal.html', 'utf8');
await mkdir('../artifacts', { recursive: true });
const file = '../artifacts/Decision-Rehearsal.html';
await writeFile(
  file,
  page.replace('/* bundle */', () => outputFiles[0].text)
);
console.log('Open ' + file + ' in your browser.');
