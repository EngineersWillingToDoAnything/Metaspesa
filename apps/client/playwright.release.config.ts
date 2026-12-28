import { defineConfig, devices } from '@playwright/test';

const seconds = 1000;
const actionSeconds = 15;
const navigationSeconds = 30;
const testSeconds = 240;

export default defineConfig({
  expect: { timeout: actionSeconds * seconds },
  outputDir:
    process.env.METASPESA_BROWSER_RESULTS ??
    './test-results/playwright-release',
  reporter: [['list', { printSteps: true }]],
  retries: 0,
  testDir: './test/release',
  timeout: testSeconds * seconds,
  use: {
    ...devices['Desktop Firefox'],
    actionTimeout: actionSeconds * seconds,
    baseURL: process.env.METASPESA_BROWSER_ORIGIN,
    navigationTimeout: navigationSeconds * seconds,
  },
  workers: 1,
});
