import { defineConfig, devices } from '@playwright/test';

// The address of the app that run.mjs starts.
export default defineConfig({
  testDir: './tests',
  fullyParallel: true,
  reporter: 'list',
  use: {
    baseURL: 'http://localhost:8081',
    trace: 'retain-on-failure',
  },
  projects: [
    // Logs in once for each role. The tests start from the saved logins.
    { name: 'login', testMatch: 'login.setup.ts' },
    { name: 'chromium', use: { ...devices['Desktop Chrome'] }, dependencies: ['login'] },
  ],
});
