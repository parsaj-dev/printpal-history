import { defineConfig, devices } from '@playwright/test';

// Browser tests. They drive the real app against a real API with demo data seeded:
//   docker compose up --build     (in the repository root)
//   npm run e2e
// To run them against a deployed site instead, set E2E_BASE_URL and E2E_API_URL.
const live = process.env['E2E_BASE_URL'];
export default defineConfig({
  testDir: './e2e',
  testMatch: '*.e2e.ts',
  fullyParallel: true,
  forbidOnly: !!process.env['CI'],
  retries: process.env['CI'] ? 1 : 0,
  reporter: process.env['CI'] ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: live ?? 'http://localhost:4200',
    trace: 'retain-on-failure',
    ...devices['Desktop Chrome'],
    // Set E2E_BROWSER to a Chrome or Chromium binary where Playwright's own download cannot run.
    launchOptions: process.env['E2E_BROWSER'] ? { executablePath: process.env['E2E_BROWSER'] } : {},
  },
  webServer: live
    ? undefined
    : {
        command: 'npm run start -- --port 4200',
        url: 'http://localhost:4200',
        reuseExistingServer: !process.env['CI'],
        timeout: 120_000,
      },
});
