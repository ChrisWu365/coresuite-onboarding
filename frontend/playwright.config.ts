import { defineConfig, devices } from '@playwright/test'

// E2E tests run against the real Compose stack (Caddy + API + Postgres), never against mocks:
// their job is to catch what unit and integration tests cannot see - the browser, the proxy and the built SPA together.
export default defineConfig({
  testDir: './e2e',
  // Runs in two halves around a backup and restore of the whole stack, in CI only (see the spec).
  testIgnore: process.env.RESTORE_STATE ? [] : 'restore.spec.ts',
  // Tests share one seeded admin account and one database, so they run one at a time.
  workers: 1,
  fullyParallel: false,
  forbidOnly: !!process.env.CI,
  // One retry in CI tells a broken test (fails twice) from a flaky one (passes on the retry); a flaky test still fails
  // the run, so it is fixed rather than hidden behind a green build (docs/rules/03-verification.md §4).
  retries: process.env.CI ? 1 : 0,
  failOnFlakyTests: !!process.env.CI,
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
