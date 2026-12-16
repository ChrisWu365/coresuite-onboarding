# Slice 36 retrospective: Backup and restore

- **Slice doc**: `docs/slices/36-backup-and-restore.md` (ACs AC-36.1–36.19)
- **Branch(es)**: `feat/36-backup-and-restore`
- **Delivered**: 2026-12-17 (Human Gate 2 approved)

The same branch carries the multi-tenant roadmap (PRD §14, slice docs 29-38), planned in the same session.

## 1. Human Steering & Architectural Decisions

- **Backup before the tenant migration**: slice 36 is delivered first and must be live before slice 29 is deployed, because slice 29 changes every HR table (recommended)
- **Outside copy**: the human's own computer, not a storage bucket, for now; to be reviewed at the launch checklist (against the recommendation: an object storage bucket outside the server)
- **`age` with a public key**: chosen over a password on the server, so the server can make backups but not open them; the private key stays offline (recommended)
- **Scripts on the host with a systemd timer**: chosen over a backup container, because the container limits already take 3.75 GB of the 4 GB (recommended)
- **Server keeps 7 days, not 7 files**: AC-36.5 reworded at Gate 2 after the audit showed that backups before deploys use up the count (recommended)
- **Pull request before the merge**: this slice only, so that the new CI cycle does not run for the first time on `main` (recommended)
- **Restore refuses while email is switched on**: added at Gate 1b, so that a rehearsal cannot email real people (recommended)

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `deploy/backup.sh` (retention) | Keeping 7 files counted the backups before deploys too, so a few deploys pushed out nightly ones the computer had not fetched | fixed: never fewer than 7, and everything of the last 7 days |
| should-fix | `deploy/restore.sh` (file check) | Read the document list from the restored table, which slice 29 changes; a version mismatch would have failed after the data was replaced | fixed: the list is saved in the backup |
| should-fix | `deploy/backup.test.mjs` | The retry that succeeds was not tested, only the one that gives up | fixed |
| should-fix | `.github/workflows/ci.yml` | The check that a second restore is refused passed on any error | fixed: it looks for the reason |
| must-fix (CI, after the merge) | `scripts/fetch-backup.mjs`, `deploy/test-support.mjs` | SonarCloud S8701 / S8705 / S8707 (command-line values reached ssh and file paths) and S4036 (programs found through PATH) failed the new-code security rating (run 49788064892). The same rules had failed slices 00 and 09, and the Gate 2 summary did not name the S4036 places as `03-verification.md` §5 asks | fixed on `fix/36-fetch-backup-arguments`: the script takes no arguments (SSH settings in `~/.ssh/config`, backups in the current folder), programs by full path, the fakes named as test code |
| nit | `deploy/restore.test.mjs` | A test title claimed AC-36.13, which it does not prove | fixed: claim removed, see §3 |
| nit | `deploy/restore.sh` | A database error message could quote a row with personal data | fixed: only the kind of error and the table are shown |
| nit | `deploy/restore.sh` | Decrypted data was unpacked in `/tmp`, which is in memory on newer Debian | fixed: next to the backup, removed afterwards |
| nit | `scripts/fetch-backup.mjs` | A stalled download had no time limit | fixed |
| nit | `deploy/backup.sh` | A run stopped at the last step could leave a checksum file behind | fixed |
| nit | `deploy/README.md` | Unquoted paths in the scheduled task; unclear which password works in a rehearsal | fixed |
| nit | `deploy/backup.test.mjs` | The deploy-order test depended on indentation | fixed |

## 3. Drift & Tech Debt Watch

- **AC-36.17 is open**: the rehearsal with a production backup is a human step. Trigger: before slice 29 is deployed. Its time and result go here.
- **AC-36.13 has no automated test**: CI backs up and restores the same version. It rests on the migrations at start and is tried in the rehearsal, which uses a newer version than the backup. Trigger: slice 29 can add a test that migrates a database with data.
- **Two copies, one place**: the server and one computer do not survive every accident. Trigger: launch checklist, before the first outside customer.
- **Deleted personal data stays in backups for up to 6 months**: the privacy documents must say so. Trigger: launch checklist.
- **The first deploy after this slice is refused until `bootstrap-vps.sh` has been run again** with the two public keys. On purpose, and the message says so.

## 4. Time & Token Usage

- **Agent time**: about 0:48 up to Human Gate 2

```text
Session 7079b62e-fcd9-4e80-bfa2-46d13aff5986  2026-12-15 11:28Z → 2026-12-16 10:52Z (wall 23 h 24 min)
  First prompt: <ide_opened_file>The user opened the file d:\1_Projects\github\human-resource-management\docs\slices
  Branches: main, feat/29-tenant-foundation, feat/36-backup-and-restore
  Models: claude-opus-5-5
  Active 39 min 37 s | 56 requests | 108 tool calls | output 177,600 | fresh input 606,330 | cache read 9,974,241
  Wall split: active 39 min 37 s | waiting on the human 22 h 35 min | waiting on background work 9 min 14 s
  Time per tool: Bash 63× 19 min 30 s | Write 25× 13 min 44 s | Agent 3× 2 min 51 s | WebSearch 8× 1 min 10 s | Edit 5× 0 min 39 s | Read 2× 0 min 10 s | ToolSearch 1× 0 min 0 s
      4 min 11 s  Bash: Run gate 3: lint, types, unit tests and build
      4 min 10 s  Bash: Run gate 4: the full browser E2E suite including the restore spec
      2 min 17 s  Agent: Verify EF and Finbuckle v10 facts
      1 min 46 s  Bash: Create the slice 29 branch
      1 min 26 s  Bash: Apply the audit fixes and run all script tests
```

The session also covers the research, the tenant roadmap and slice docs 29-38, not only slice 36.

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `code-auditor` | Sonnet | audit | 5 min 28 s | 111,657 | 17 |

`backend-dev` and `frontend-dev` were not used: the slice has no application code.

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 1 | +62 / −0 |
| docs | 15 | +820 / −6 |
| production | 13 | +1366 / −3 |

Hand-written production files: 13 (+1366 / −3)
```
