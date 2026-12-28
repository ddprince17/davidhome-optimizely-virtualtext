import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: import.meta.dirname,
  testMatch: 'alloy.spec.mjs',
  workers: 1,
  retries: 0,
  timeout: 60_000,
  reporter: 'list',
  outputDir: process.env.VIRTUALTEXT_RESULTS_DIR,
  use: {
    actionTimeout: 10_000,
    baseURL: process.env.VIRTUALTEXT_BASE_URL,
    launchOptions: { executablePath: process.env.VIRTUALTEXT_CHROME_PATH },
    screenshot: 'only-on-failure'
  }
});
