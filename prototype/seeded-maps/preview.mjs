import { spawn } from 'node:child_process';
import { createReadStream } from 'node:fs';
import { stat } from 'node:fs/promises';
import { createServer } from 'node:http';
import { dirname, extname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const directory = dirname(fileURLToPath(import.meta.url));
const base = '/prototype/seeded-maps/';
const mime = {
  '.html': 'text/html; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.ttf': 'font/ttf',
};
const fonts = new Set(['/assets/fonts/Nunito-Variable.ttf', '/assets/fonts/IBMPlexMono-Medium.ttf']);
const entryFiles = new Set(['index.html', 'survey.css']);

const server = createServer(async (request, response) => {
  if (request.method !== 'GET' && request.method !== 'HEAD') {
    response.writeHead(405, { Allow: 'GET, HEAD' }).end();
    return;
  }
  const { pathname, search } = new URL(request.url, 'http://localhost');
  if (pathname === '/') {
    response.writeHead(302, { Location: base + search }).end();
    return;
  }
  const relative = pathname.slice(base.length) || 'index.html';
  const servedFromPrototype = pathname.startsWith(base)
    && (entryFiles.has(relative) || /^src\/[a-z-]+\.js$/.test(relative));
  const file = servedFromPrototype ? resolve(directory, relative)
    : fonts.has(pathname) ? resolve(directory, '../..', pathname.slice(1)) : null;
  try {
    if (!file) throw new Error('Unknown file');
    const info = await stat(file);
    if (!info.isFile()) throw new Error('Unknown file');
    response.writeHead(200, {
      'Content-Type': mime[extname(file)],
      'Content-Length': info.size,
      'Cache-Control': 'no-store',
      'X-Content-Type-Options': 'nosniff',
    });
    if (request.method === 'HEAD') response.end();
    else createReadStream(file).on('error', () => response.destroy()).pipe(response);
  } catch {
    response.writeHead(404, { 'Content-Type': 'text/plain; charset=utf-8' }).end('File not found');
  }
});

const defaultPort = 4173;
server.on('error', (error) => {
  if (error.code === 'EADDRINUSE') server.listen(0, '127.0.0.1');
  else {
    console.error(`Unable to start Reef Survey (${error.message}).`);
    process.exitCode = 1;
  }
});
server.on('listening', () => {
  const address = new URL(`http://127.0.0.1:${server.address().port}${base}`);
  const seed = process.argv.find((argument) => argument.startsWith('--seed='));
  if (seed) address.searchParams.set('seed', seed.slice(7));
  console.log(`Reef Survey is open at ${address.href}`);
  console.log('Keep this window open while exploring. Press Ctrl+C to stop the server.');
  if (process.argv.includes('--open')) {
    const [command, arguments_] = process.platform === 'win32' ? ['rundll32.exe', ['url.dll,FileProtocolHandler', address.href]]
      : process.platform === 'darwin' ? ['open', [address.href]] : ['xdg-open', [address.href]];
    const browser = spawn(command, arguments_, { stdio: 'ignore', windowsHide: true });
    browser.on('error', () => console.log('Open the address above in your browser.'));
    browser.unref();
  }
});
server.listen(defaultPort, '127.0.0.1');
