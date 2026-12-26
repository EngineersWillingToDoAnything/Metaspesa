/* eslint-disable @typescript-eslint/no-magic-numbers */
import { defineConfig, devices } from '@playwright/test';

const port = Number(process.env.PLAYWRIGHT_PORT ?? 3000);
const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? `http://localhost:${port}`;
const shouldStartServer = process.env.PLAYWRIGHT_START_SERVER !== 'false';

export default defineConfig({
  expect: {
    toHaveScreenshot: {
      maxDiffPixelRatio: 0.05,
    },
  },
  fullyParallel: true,
  outputDir: 'test-results/playwright',
  projects: [
    {
      name: 'firefox-e2e',
      testDir: './test/e2e',
      testIgnore: /.*\.visual\.spec\.ts/,
      use: { ...devices['Desktop Firefox'] },
    },
    {
      name: 'firefox-visual',
      testDir: './test/e2e',
      testMatch: /.*\.visual\.spec\.ts/,
      use: { ...devices['Desktop Firefox'] },
    },
  ],
  reporter: [['list'], ['html', { open: 'never' }]],
  testDir: './test/e2e',
  use: {
    baseURL,
    trace: 'retain-on-failure',
  },
  webServer: shouldStartServer
    ? {
        command: `npm run dev -- --hostname 127.0.0.1 --port ${port}`,
        env: {
          NEXT_PUBLIC_REST_API_URL:
            process.env.NEXT_PUBLIC_REST_API_URL ??
            'http://localhost:4001/api/v1',
          NODE_ENV: 'test',
        },
        reuseExistingServer: true,
        timeout: 120_000,
        url: baseURL,
      }
    : undefined,
});
