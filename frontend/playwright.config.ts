import { defineConfig, devices } from '@playwright/test'

// E2E tests run against the real Compose stack (Caddy + API + Postgres), never against mocks:
// their job is to catch what unit and integration tests cannot see - the browser, the proxy and the built SPA together.
export default defineConfig({
  testDir: './e2e',
  // Tests share one seeded admin account and one database, so they run one at a time.
  workers: 1,
  fullyParallel: false,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? [['github'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'https://localhost',
    // Caddy serves "localhost" with a certificate from its own internal CA.
    ignoreHTTPSErrors: true,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
})
