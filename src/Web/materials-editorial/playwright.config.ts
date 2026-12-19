import { defineConfig } from '@playwright/test';

/** Runs against the stack of docker-compose: the panel inside the page of a main application. */
export default defineConfig({
  testDir: 'smoke',
  fullyParallel: true,
  workers: 4,
  timeout: 45_000,
  expect: { timeout: 10_000 },
  reporter: 'list',
  use: {
    baseURL: process.env['HOST_URL'] ?? 'http://localhost:18121',
    channel: process.env['BROWSER_CHANNEL'],
    actionTimeout: 10_000,
    viewport: { width: 1440, height: 900 },
    screenshot: 'only-on-failure',
  },
});
