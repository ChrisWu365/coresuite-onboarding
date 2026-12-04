#!/usr/bin/env node
// Diff size of a review cycle, for the "Diff size" table of a quality record (AGENTS.md §7 step 6a).
// Files are classified the way the cycle-size rule counts them (AGENTS.md §4 Phase 3): only hand-written
// production files (code and config) count toward the limit of about 10; tests, generated files and docs do not.
//
// Usage: node scripts/diff-size.mjs [<git range>]
//   before the cycle's commit:  node scripts/diff-size.mjs                  (working tree + untracked vs main)
//   merged cycle:               node scripts/diff-size.mjs <merge>^1..<merge>
// Binary files count as files with 0 lines. A rename counts once, under its new path.

import { execFileSync } from 'node:child_process'
import { readFileSync } from 'node:fs'

const PRODUCTION_FILE_LIMIT = 10

// Order matters: the first matching category wins.
const categories = [
  {
    name: 'generated',
    test: (p) =>
      /(^|\/)Migrations\//.test(p) ||
      /(^|\/)package-lock\.json$/.test(p) ||
      ['backend/src/CoreSuite.Api/openapi.json', 'frontend/src/api/schema.d.ts', 'frontend/src/routeTree.gen.ts'].includes(p),
  },
  {
    name: 'tests',
    test: (p) => p.startsWith('backend/tests/') || p.startsWith('frontend/e2e/') || p.startsWith('frontend/src/test/') || /\.test\.tsx?$/.test(p),
  },
  { name: 'docs', test: (p) => p.startsWith('docs/') || p.startsWith('.ai/') || p.endsWith('.md') },
  { name: 'production', test: () => true },
]

const git = (args) => execFileSync('git', args, { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 })

// -z keeps paths with spaces or non-ASCII characters unquoted. A rename is "added\tremoved\t" followed by
// the old and the new path as separate fields; everything else is "added\tremoved\tpath".
function parseNumstat(output) {
  const fields = output.split('\0')
  const rows = []
  for (let i = 0; i < fields.length; i++) {
    if (fields[i] === '') continue
    const [added, removed, path] = fields[i].split('\t')
    if (path === '') {
      rows.push({ added, removed, path: fields[i + 2] })
      i += 2
    } else {
      rows.push({ added, removed, path })
    }
  }
  return rows
}

// Untracked files are invisible to git diff; count them as wholly added.
function untrackedRows() {
  return git(['ls-files', '-z', '--others', '--exclude-standard'])
    .split('\0')
    .filter(Boolean)
    .map((path) => {
      const content = readFileSync(path)
      if (content.includes(0)) return { added: '-', removed: '-', path }
      const lines = content.toString('utf8').split('\n').length - (content.at(-1) === 10 ? 1 : 0)
      return { added: String(lines), removed: '0', path }
    })
}

// Without a range: the working tree (staged and unstaged) plus untracked files against main, so the record
// can be written before the cycle's single commit.
function rows(range) {
  if (range) return parseNumstat(git(['diff', '--numstat', '-z', '-M', range]))
  return [...parseNumstat(git(['diff', '--numstat', '-z', '-M', 'main'])), ...untrackedRows()]
}

function main() {
  const range = process.argv[2]
  const totals = Object.fromEntries(categories.map((c) => [c.name, { files: 0, added: 0, removed: 0 }]))

  for (const { added, removed, path } of rows(range)) {
    const bucket = totals[categories.find((c) => c.test(path)).name]
    bucket.files += 1
    bucket.added += added === '-' ? 0 : Number(added)
    bucket.removed += removed === '-' ? 0 : Number(removed)
  }

  console.log(`Range: ${range ?? 'working tree (incl. untracked files) vs main'}\n`)
  console.log('| Category | Files | Lines + / − |')
  console.log('|---|---|---|')
  for (const c of categories) {
    const t = totals[c.name]
    console.log(`| ${c.name} | ${t.files} | +${t.added} / −${t.removed} |`)
  }
  const prod = totals.production
  const verdict = prod.files <= PRODUCTION_FILE_LIMIT ? 'within' : 'over'
  console.log(`\nHand-written production files: ${prod.files} (${verdict} the limit of about ${PRODUCTION_FILE_LIMIT}).`)
  console.log(`Index cell: ${prod.files} (+${prod.added} / −${prod.removed})`)
}

main()
