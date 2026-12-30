#!/usr/bin/env node
// Browser E2E gate against an isolated stack (AGENTS.md §5 gate 4), as one command that matches one allow rule.
//
// Usage (from the repo root): node scripts/e2e.mjs
// 1. Stops the human's local stack (the folder's default Compose project) if any of its services run.
// 2. Builds and starts the isolated project `coresuite-e2e` (docker-compose.yml plus docker-compose.e2e.yml) and waits for https://localhost/api/health = 200.
// 3. Runs Playwright (`npm run e2e` in frontend/) with the stack's ADMIN_EMAIL / ADMIN_PASSWORD, taken from
//    `docker compose config` (so .env quoting, comments and `$` interpolation resolve exactly as for the stack);
//    the values are passed through the environment only and never printed.
//    Then checks that the api's metrics and logs reached Prometheus and Loki (scripts/check-observability.mjs,
//    AC-18.17) with the stack's Grafana password, resolved the same way and never printed.
// 4. Always removes the isolated stack with its volumes and restarts the local stack if it was running.
// In a git worktree it uses the main checkout's .env and stops and restarts the main checkout's stack: both hold ports 80 and 443.
// Exits with Playwright's exit code, or 1 when the stack could not be started or became healthy within 180 s.

import { spawnSync, execFileSync } from 'node:child_process'
import { readFileSync, statSync } from 'node:fs'
import { request } from 'node:https'
import { createServer } from 'node:net'
import { setTimeout as sleep } from 'node:timers/promises'
import { fileURLToPath } from 'node:url'
import path from 'node:path'

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const E2E_PROJECT = 'coresuite-e2e'
// The E2E stack layers docker-compose.e2e.yml (higher public rate limits: every spec calls from one client IP; a test mailbox).
const E2E_COMPOSE = ['compose', '-p', E2E_PROJECT, '-f', 'docker-compose.yml', '-f', 'docker-compose.e2e.yml']

// In a worktree `.git` is a file that names <main checkout>/.git/worktrees/<name>. Compose reads both variables; what the
// caller has set wins, and the E2E stack names its own project.
const gitEntry = path.join(repoRoot, '.git')
if (statSync(gitEntry).isFile()) {
  const gitDir = path.resolve(repoRoot, readFileSync(gitEntry, 'utf8').replace(/^gitdir:/, '').trim())
  const mainRoot = path.resolve(gitDir, '..', '..', '..')
  process.env.COMPOSE_ENV_FILES ??= path.join(mainRoot, '.env')
  // The name Compose gives the main checkout's stack: its folder name, lower case, without other characters.
  process.env.COMPOSE_PROJECT_NAME ??= path.basename(mainRoot).toLowerCase().replace(/[^a-z0-9_-]/g, '')
}

const HEALTH_URL = 'https://localhost/api/health'
const HEALTH_TIMEOUT_SECONDS = 180

// Ctrl+C reaches a running child process too, which ends it; the handler only records the interrupt so that
// the health wait stops early and the cleanup below still runs.
let interrupted = false
process.on('SIGINT', () => {
  interrupted = true
  console.error('Interrupted: cleaning up the E2E stack...')
})

// Returns the exit code; a process that cannot be spawned counts as exit code 1, so cleanup steps never throw.
function run(command, args, options = {}) {
  console.log(`> ${command} ${args.join(' ')}`)
  // npm is a .cmd shim on Windows, which Node only starts through cmd.exe. The arguments are constants.
  const [file, fileArgs] =
    process.platform === 'win32' && command === 'npm'
      ? [process.env.ComSpec ?? 'cmd.exe', ['/d', '/s', '/c', 'npm', ...args]]
      : [command, args]
  const result = spawnSync(file, fileArgs, { cwd: repoRoot, stdio: 'inherit', ...options })
  if (result.error) {
    console.error(`Could not run ${command}: ${result.error.message}`)
    return 1
  }
  return result.status ?? 1
}

// The address of the test mailbox on this machine; Docker chose the port (docker-compose.e2e.yml).
function mailboxUrl() {
  const [command, ...args] = ['docker', ...E2E_COMPOSE, 'port', 'mailbox', '8025']
  const result = spawnSync(command, args, { cwd: repoRoot, encoding: 'utf8' })
  const address = result.stdout?.trim()
  if (result.status !== 0 || !address) throw new Error('The test mailbox of the E2E stack does not run.')
  return `http://${address}`
}

// The admin account exactly as Compose resolves it for the api service. The output holds secrets: never printed.
function readAdminAccount() {
  const json = execFileSync('docker', ['compose', 'config', '--format', 'json'], {
    cwd: repoRoot,
    encoding: 'utf8',
    stdio: ['ignore', 'pipe', 'inherit'],
    maxBuffer: 16 * 1024 * 1024,
  })
  const { services } = JSON.parse(json)
  const { ADMIN_EMAIL, ADMIN_PASSWORD } = services.api.environment ?? {}
  if (!ADMIN_EMAIL || !ADMIN_PASSWORD) throw new Error('.env must set ADMIN_EMAIL and ADMIN_PASSWORD.')
  const GRAFANA_ADMIN_PASSWORD = services.grafana?.environment?.GF_SECURITY_ADMIN_PASSWORD
  if (!GRAFANA_ADMIN_PASSWORD) throw new Error('.env must set GRAFANA_ADMIN_PASSWORD.')
  return { ADMIN_EMAIL, ADMIN_PASSWORD, GRAFANA_ADMIN_PASSWORD }
}

// Caddy serves "localhost" with a certificate from its own internal CA, so it is not verified here (localhost only).
function healthStatus() {
  return new Promise((resolve) => {
    const req = request(HEALTH_URL, { rejectUnauthorized: false, timeout: 5000 }, (res) => {
      res.resume()
      resolve(res.statusCode)
    })
    req.on('timeout', () => req.destroy())
    req.on('error', () => resolve(0))
    req.end()
  })
}

// A loopback port the operating system says is free now. A fixed one can be taken by another program, or reserved by
// Windows (Hyper-V and WSL reserve changing blocks of the dynamic port range), and then the stack does not start.
function freePort() {
  return new Promise((resolve, reject) => {
    const server = createServer()
    server.on('error', reject)
    server.listen(0, '127.0.0.1', () => {
      const { port } = server.address()
      server.close(() => resolve(port))
    })
  })
}

async function waitForHealth() {
  const deadline = Date.now() + HEALTH_TIMEOUT_SECONDS * 1000
  while (Date.now() < deadline && !interrupted) {
    if ((await healthStatus()) === 200) return true
    await sleep(2000)
  }
  return false
}

const admin = readAdminAccount()
const localServices = execFileSync('docker', ['compose', 'ps', '--services', '--status', 'running'], { cwd: repoRoot, encoding: 'utf8' })
  .split(/\r?\n/)
  .filter(Boolean)
const localWasRunning = localServices.length > 0

let exitCode = 1
try {
  if (localWasRunning && run('docker', ['compose', 'stop']) !== 0) throw new Error('Could not stop the local stack.')
  // The E2E stack never sends real mail: docker-compose.e2e.yml gives the api the test mailbox and switches Grafana's email
  // off. Empty here too (a shell variable beats .env in Compose), so the real key is not even at hand while it starts.
  // Grafana is only read by the check below, so its host port is whatever is free.
  const grafanaPort = String(await freePort())
  const upEnv = { ...process.env, RESEND_API_KEY: '', EMAIL_FROM: '', GRAFANA_PORT: grafanaPort }
  if (run('docker', [...E2E_COMPOSE, 'up', '-d', '--build'], { env: upEnv }) !== 0) throw new Error('Could not start the E2E stack.')
  console.log(`Waiting for ${HEALTH_URL} ...`)
  if (!(await waitForHealth())) {
    throw new Error(interrupted ? 'Interrupted.' : `${HEALTH_URL} did not return 200 within ${HEALTH_TIMEOUT_SECONDS} s.`)
  }
  exitCode = run('npm', ['run', 'e2e'], {
    cwd: path.join(repoRoot, 'frontend'),
    // The database is new, so the spec that needs an empty company can run (frontend/playwright.config.ts, `first-run`).
    env: { ...process.env, ADMIN_EMAIL: admin.ADMIN_EMAIL, ADMIN_PASSWORD: admin.ADMIN_PASSWORD, E2E_FRESH_STACK: '1', E2E_MAILBOX_URL: mailboxUrl() },
  })
  if (exitCode === 0) {
    // The api writes its startup entry only when it starts, and its first start raced Loki's readiness (export never
    // waits, AC-18.10). Restarted now, Loki is certainly up, so the entry the check looks for exists.
    if (run('docker', [...E2E_COMPOSE, 'restart', 'api']) !== 0 || !(await waitForHealth())) {
      exitCode = 1
      throw new Error('The api did not come back after its restart.')
    }
    // The running node binary by its full path, so no PATH lookup is involved.
    exitCode = run(process.execPath, ['scripts/check-observability.mjs'], {
      env: {
        ...process.env,
        GRAFANA_ADMIN_PASSWORD: admin.GRAFANA_ADMIN_PASSWORD,
        GRAFANA_URL: `http://127.0.0.1:${grafanaPort}`,
      },
    })
  }
} catch (error) {
  console.error(error.message)
} finally {
  // Cleanup failures are reported and fail the run, but never skip the local-stack restart.
  if (run('docker', [...E2E_COMPOSE, 'down', '-v']) !== 0) {
    console.error(`Could not remove the ${E2E_PROJECT} stack; remove it by hand.`)
    exitCode ||= 1
  }
  // Only what was running before: a local stack may run with some of its services stopped.
  if (localWasRunning && run('docker', ['compose', 'start', ...localServices]) !== 0) {
    console.error('Could not restart the local stack; run `docker compose start` from the repo root.')
    exitCode ||= 1
  }
}
console.log(`E2E ${exitCode === 0 ? 'passed' : `failed (exit code ${exitCode})`}.`)
process.exit(exitCode)
