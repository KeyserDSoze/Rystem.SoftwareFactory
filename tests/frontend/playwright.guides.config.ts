import { defineConfig } from '@playwright/test';
export default defineConfig({
  testDir: '.',
  testMatch: '**/*.guide.ts',
  use: { baseURL: 'http://127.0.0.1:4173', browserName: 'chromium', launchOptions: process.env.FACTORY_CHROMIUM_PATH ? { executablePath: process.env.FACTORY_CHROMIUM_PATH } : {}, viewport: { width: 1440, height: 900 } },
  webServer: {
    command: 'npm --prefix ../../src/frontend run dev -- --port 4173',
    cwd: '.', url: 'http://127.0.0.1:4173', reuseExistingServer: false
  }
});
