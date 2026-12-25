import { readdirSync, readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { expect, test } from '@playwright/test';

const dist = fileURLToPath(new URL('../../web/dist/', import.meta.url));

/** The source files that went into a build, from the list the build writes. */
function sourcesOf(build: string): string[] {
  const { inputs } = JSON.parse(readFileSync(`${dist}${build}/browser-stats.json`, 'utf8'));
  return Object.keys(inputs).map((name) => name.replaceAll('\\', '/'));
}

/** Everything the browser can load, as one text. */
function textOf(build: string): string {
  const folder = `${dist}${build}/browser/`;
  return readdirSync(folder, { recursive: true, encoding: 'utf8' })
    .filter((name) => /\.(js|css|html)$/.test(name))
    .map((name) => readFileSync(folder + name, 'utf8'))
    .join('\n');
}

const isDemo = (source: string) => source.includes('src/demo/');

// Texts of the demo: the banner, its link, a button, the note of the export and a customer of the sample data.
const traces = [
  'Demo with sample data',
  'See the code',
  'Enter as manager',
  'Works in the full version',
  'Hair Salon Kamm und Schere',
];

test('the normal build has none of the demo code', () => {
  const sources = sourcesOf('web');

  expect(sources).toContain('src/main.ts');
  expect(sources.filter(isDemo)).toEqual([]);
  const text = textOf('web');
  expect(traces.filter((trace) => text.includes(trace))).toEqual([]);
});

// Without this the test above would also pass when it looks for the wrong things.
test('the demo build has all of it, and no page it replaces', () => {
  const sources = sourcesOf('demo');

  expect(sources.filter(isDemo)).toContain('src/demo/memory-backend.ts');
  expect(sources).not.toContain('src/main.ts');
  const text = textOf('demo');
  expect(traces.filter((trace) => !text.includes(trace))).toEqual([]);
  expect(text).not.toContain('Enter your password.');
});
