import { defineConfig, devices } from '@playwright/test';

const demo = 'http://localhost:8082/work-orders-dotnet-angular/';

export default defineConfig({
  testDir: '.',
  outputDir: '../test-results',
  fullyParallel: true,
  reporter: 'list',
  use: {
    ...devices['Desktop Chrome'],
    baseURL: demo,
    trace: 'retain-on-failure',
  },
  webServer: { command: 'node server.mjs', url: demo },
});
