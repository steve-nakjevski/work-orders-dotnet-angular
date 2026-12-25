// Serves the built demo the way a host of static files does: from a folder of the site, with a
// 404 for every address that is not a file.
import { createReadStream, existsSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';

const files = fileURLToPath(new URL('../../web/dist/demo/browser', import.meta.url));
const folder = '/work-orders-dotnet-angular/';
const port = 8082;

const types = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript',
  '.css': 'text/css',
  '.ico': 'image/x-icon',
  '.svg': 'image/svg+xml',
  '.woff2': 'font/woff2',
};

createServer((request, response) => {
  const { pathname } = new URL(request.url, `http://localhost:${port}`);
  // normalize takes the ".." out, so an address can't leave the folder.
  const name = normalize(pathname.slice(folder.length) || 'index.html');
  const file = join(files, name);

  if (
    !pathname.startsWith(folder) ||
    name.startsWith('..') ||
    !existsSync(file) ||
    !statSync(file).isFile()
  ) {
    response.writeHead(404).end('Not found');
    return;
  }

  response.writeHead(200, { 'Content-Type': types[extname(file)] ?? 'application/octet-stream' });
  createReadStream(file).pipe(response);
}).listen(port, '127.0.0.1');
