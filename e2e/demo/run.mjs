// Builds the browser demo and the normal app, and runs the Playwright tests against the files.
// It needs no Docker, because the demo has no server.
//
//   npm run demo                  builds and tests
//   npm run demo -- --headed      arguments go on to "playwright test"
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const e2e = fileURLToPath(new URL('..', import.meta.url));
const web = fileURLToPath(new URL('../../web', import.meta.url));

// The tools are started with node itself. npx is a script on Windows and would need a shell.
const node = (args, cwd) =>
  new Promise((resolve) => {
    spawn(process.execPath, args, { cwd, stdio: 'inherit' }).on('close', (code) =>
      resolve(code ?? 1),
    );
  });

// The list of the files that went into a build comes with --stats-json.
const build = (configuration) =>
  node(
    [
      'node_modules/@angular/cli/bin/ng.js',
      'build',
      '--stats-json',
      '--configuration',
      configuration,
    ],
    web,
  );

const builds = await Promise.all([build('production'), build('demo')]);
if (builds.some((code) => code !== 0)) {
  console.error('A build did not work.');
  process.exit(1);
}

const playwright = 'node_modules/@playwright/test/cli.js';
const config = ['--config', 'demo/playwright.config.ts'];
process.exit(await node([playwright, 'test', ...config, ...process.argv.slice(2)], e2e));
