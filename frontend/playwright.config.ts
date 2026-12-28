import { defineConfig, devices } from '@playwright/test'
import { storageStatePath } from './e2e/support/sign-in'

// The set-up checklist needs a company with nothing in it, which only a stack made for this run has: scripts/e2e.mjs and CI's
// first run say so. A second run on the same stack, and the restore halves, leave that project out.
const freshStack = !!process.env.E2E_FRESH_STACK

// E2E tests run against the real Compose stack (Caddy + API + Postgres), never against mocks:
// their job is to catch what unit and integration tests cannot see - the browser, the proxy and the built SPA together.
export default defineConfig({
  testDir: './e2e',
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
  projects: [
    // Signs the admin in once and sets up two-factor sign-in (AC-38.13); the other projects start from its saved state.
    { name: 'setup', testMatch: /auth\.setup\.ts/, use: { ...devices['Desktop Chrome'] } },
    // AC-48.22: the set-up checklist needs a company with nothing in it, so it runs before any spec adds data. No retry: a
    // second attempt would find the set-up half done and hide the failure.
    ...(freshStack
      ? [{ name: 'first-run', dependencies: ['setup'], testMatch: 'first-run.spec.ts', retries: 0, use: { ...devices['Desktop Chrome'], storageState: storageStatePath } }]
      : []),
    {
      name: 'chromium',
      dependencies: [freshStack ? 'first-run' : 'setup'],
      // restore.spec.ts runs in two halves around a backup and restore of the whole stack, in CI only (see the spec).
      // account-security.spec.ts changes the admin's password and so ends the saved trust cookie (AC-32.15): it runs last.
      testIgnore: [process.env.RESTORE_STATE ? '' : 'restore.spec.ts', 'first-run.spec.ts', 'account-security.spec.ts'].filter(Boolean),
      use: { ...devices['Desktop Chrome'], storageState: storageStatePath },
    },
    {
      name: 'account-security',
      dependencies: ['chromium'],
      testMatch: 'account-security.spec.ts',
      use: { ...devices['Desktop Chrome'], storageState: storageStatePath },
    },
  ],
})
