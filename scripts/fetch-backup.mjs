#!/usr/bin/env node
// Copies new backups from the server to this computer and removes old ones here (Slice 36; set-up: deploy/README.md).
// Run every day by the Windows Task Scheduler, in the folder that holds the backups:
//
//   cd D:\coresuite-backups; node <repository>\scripts\fetch-backup.mjs
//
// The server, user and SSH key come from the host "coresuite-backup" in ~/.ssh/config. The script takes no arguments, so
// nothing from a command line reaches ssh or a file path (SonarCloud S8701, S8705, S8707).
// The SSH key can only list and send backups (deploy/backup-serve.sh), and the files are encrypted: neither the age
// private key nor DATA_ENCRYPTION_KEY belongs on the disk that holds them. Shows a message on the screen, and exits 1,
// when something is wrong. Uses Node built-ins only.
import { spawn, spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { createWriteStream, existsSync, readdirSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { join, sep } from 'node:path';
import { Transform } from 'node:stream';
import { pipeline } from 'node:stream/promises';
import { fileURLToPath, pathToFileURL } from 'node:url';

const DAYS = 14;
const MONTHS = 6;
const STALE_HOURS = 36;
const HOUR = 60 * 60 * 1000;
// The system's own programs, not whatever PATH finds first.
const SSH = process.platform === 'win32' ? 'C:\\Windows\\System32\\OpenSSH\\ssh.exe' : '/usr/bin/ssh';
const POWERSHELL = 'C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe';
const NAME = /^coresuite-(\d{4})(\d\d)(\d\d)T(\d\d)(\d\d)(\d\d)Z\.tar\.age$/;

/** The time in a backup's name, or null when this is not the name of a backup. */
export function backupTime(name) {
  const m = NAME.exec(name);
  return m ? Date.UTC(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6]) : null;
}

/** The names of backups among these, newest first, by the time in the name. */
function newestFirst(names) {
  return names.filter((n) => backupTime(n) !== null).sort((a, b) => backupTime(b) - backupTime(a));
}

/** The backups to keep: all of the last 14 days, the newest of each of the last 6 months, and always the newest. */
export function toKeep(names, now) {
  const backups = newestFirst(names);
  const keep = new Set(backups.slice(0, 1));
  const monthOf = (time) => new Date(time).getUTCFullYear() * 12 + new Date(time).getUTCMonth();
  const months = new Set();
  for (const name of backups) {
    const time = backupTime(name);
    if (now - time <= DAYS * 24 * HOUR) keep.add(name);
    const month = monthOf(time);
    if (monthOf(now) - month < MONTHS && !months.has(month)) {
      months.add(month);
      keep.add(name);
    }
  }
  return keep;
}

/** What is wrong with the newest of these backups, or null when it is recent enough (also used by outside-check.mjs). */
export function newestBackupProblem(names, now) {
  const [newest] = newestFirst(names);
  if (!newest) return 'The server has no backups.';
  const hours = Math.floor((now - backupTime(newest)) / HOUR);
  return hours >= STALE_HOURS ? `The server's newest backup is ${hours} hours old. Its nightly backup has stopped working.` : null;
}

/** Parses the server's listing ("<name> <bytes> <sha256>" per line); any other line is an error. */
export function parseList(text) {
  return text.split(/\r?\n/).filter(Boolean).map((line) => {
    const [name, bytes, sha256, ...rest] = line.split(' ');
    if (backupTime(name) === null || !/^\d+$/.test(bytes ?? '') || !/^[0-9a-f]{64}$/.test(sha256 ?? '') || rest.length > 0) {
      throw new Error('The server sent an unexpected list of backups.');
    }
    return { name, bytes: Number(bytes), sha256 };
  });
}

/**
 * Talks to backup-serve.sh over ssh. `get` writes to a stream; the others return the output as text. `timeout` (ms) ends a
 * request that hangs on the server while the connection stays alive; none by default, because a download may take long.
 */
export function sshServer(command = SSH, { timeout } = {}) {
  const start = (request) => {
    // Never asks for anything: an unknown host key or a missing key fails instead of waiting for an answer.
    const args = ['-o', 'IdentitiesOnly=yes', '-o', 'BatchMode=yes', '-o', 'StrictHostKeyChecking=yes', '-o', 'ConnectTimeout=20', '-o', 'ServerAliveInterval=30', '-o', 'ServerAliveCountMax=4', 'coresuite-backup', request];
    const child = spawn(command, args, { stdio: ['ignore', 'pipe', 'pipe'], windowsHide: true, timeout });
    let stderr = '';
    child.stderr.setEncoding('utf8').on('data', (text) => { stderr += text; });
    const done = new Promise((resolve, reject) => {
      child.on('error', reject);
      child.on('close', (code) => (code === 0 ? resolve() : reject(new Error(`The server could not be read (ssh exit ${code}). ${stderr.trim()}`))));
    });
    // Awaited later; without this an early failure would count as unhandled.
    done.catch(() => {});
    return { child, done };
  };
  const text = async (request) => {
    const { child, done } = start(request);
    let out = '';
    for await (const chunk of child.stdout.setEncoding('utf8')) out += chunk;
    await done;
    return out;
  };
  return {
    list: () => text('list'),
    fetched: (name) => text(`fetched ${name}`),
    get: async (name, ...streams) => {
      const { child, done } = start(`get ${name}`);
      await pipeline(child.stdout, ...streams);
      await done;
    },
  };
}

async function download(server, dir, { name, bytes, sha256 }) {
  const partial = join(dir, `${name}.partial`);
  const hash = createHash('sha256');
  let size = 0;
  const measure = new Transform({
    transform(chunk, _encoding, next) {
      hash.update(chunk);
      size += chunk.length;
      next(null, chunk);
    },
  });
  try {
    await server.get(name, measure, createWriteStream(partial));
    if (size !== bytes || hash.digest('hex') !== sha256) throw new Error(`${name} arrived damaged and was discarded.`);
    writeFileSync(join(dir, `${name}.sha256`), `${sha256}\n`);
    // The real name appears only for a complete, verified file.
    renameSync(partial, join(dir, name));
  } finally {
    rmSync(partial, { force: true });
  }
}

/** One run: fetch what is new, confirm it to the server, remove what is old. Throws when the operator must act. */
export async function fetchBackups({ server, dir, now = Date.now(), log = console.log }) {
  const offered = parseList(await server.list());
  const local = () => readdirSync(dir).filter((n) => backupTime(n) !== null);
  const keep = toKeep([...new Set([...local(), ...offered.map((b) => b.name)])], now);

  for (const backup of offered) {
    if (!keep.has(backup.name) || existsSync(join(dir, backup.name))) continue;
    await download(server, dir, backup);
    log(`Fetched ${backup.name} (${Math.ceil(backup.bytes / 1024)} KB).`);
  }

  const [newest] = newestFirst(offered.map((b) => b.name));
  if (newest) await server.fetched(newest);

  for (const name of local()) {
    if (keep.has(name)) continue;
    rmSync(join(dir, name), { force: true });
    rmSync(join(dir, `${name}.sha256`), { force: true });
    log(`Removed ${name}.`);
  }

  const problem = newestBackupProblem(offered.map((b) => b.name), now);
  if (problem) throw new Error(problem);
  log(`Up to date: ${local().length} backups in ${dir}.`);
}

/** A message window on Windows; it closes by itself after six hours, so it never blocks the next day's run. */
export function showMessage(text, run = spawnSync) {
  if (process.platform !== 'win32') return;
  const script = "(New-Object -ComObject WScript.Shell).Popup($env:BACKUP_MESSAGE, 21600, 'CoreSuite backup', 48) | Out-Null";
  run(POWERSHELL, ['-NoProfile', '-NonInteractive', '-Command', script], { env: { ...process.env, BACKUP_MESSAGE: text }, stdio: 'ignore', windowsHide: true });
}

async function main() {
  const dir = process.cwd();
  const repository = fileURLToPath(new URL('..', import.meta.url));
  if (`${dir}${sep}`.toLowerCase().startsWith(repository.toLowerCase())) throw new Error('Run this in the folder for the backups, not in the repository.');
  await fetchBackups({ server: sshServer(), dir });
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  try {
    await main();
  } catch (error) {
    console.error(error.message);
    process.exitCode = 1;
    showMessage(`${error.message}\n\nSee deploy/README.md, "Backups".`);
  }
}
