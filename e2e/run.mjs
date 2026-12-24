// Starts the whole app in Docker under its own project name, runs the Playwright tests against it
// and removes it again. The own name gives own containers and volumes, and the own ports keep it
// away from a local run, so the development database is never touched.
//
//   npm test                      all tests
//   npm test -- lifecycle         arguments go on to "playwright test"
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const project = 'workorders-e2e';
const appPort = '8081';
const health = `http://localhost:${appPort}/api/health`;

const here = fileURLToPath(new URL('.', import.meta.url));
const root = fileURLToPath(new URL('..', import.meta.url));
const env = { ...process.env, APP_PORT: appPort, DB_PORT: '5433' };

function run(command, args, cwd) {
  return spawnSync(command, args, { cwd, env, stdio: 'inherit' }).status ?? 1;
}

const compose = (...args) => run('docker', ['compose', '--project-name', project, ...args], root);

async function appAnswers() {
  const giveUpAt = Date.now() + 120_000;
  while (Date.now() < giveUpAt) {
    try {
      if ((await fetch(health)).ok) {
        return true;
      }
    } catch {
      // Not listening yet.
    }
    await new Promise((resolve) => setTimeout(resolve, 1000));
  }
  return false;
}

let result = 1;
try {
  // Volumes of a run that was stopped half way would bring old data and used-up login attempts.
  compose('down', '--volumes');

  if (compose('up', '--detach', '--build') !== 0) {
    console.error('The app did not start.');
  } else if (!(await appAnswers())) {
    console.error(`No answer from ${health} after two minutes.`);
    compose('logs', 'app');
  } else {
    // Playwright is started with node itself. npx is a script on Windows and would need a shell.
    const playwright = 'node_modules/@playwright/test/cli.js';
    result = run(process.execPath, [playwright, 'test', ...process.argv.slice(2)], here);
  }
} finally {
  compose('down', '--volumes');
}

process.exit(result);
