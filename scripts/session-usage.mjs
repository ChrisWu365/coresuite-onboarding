#!/usr/bin/env node
// Summarises the Main Session's own usage from Claude Code transcripts, for the "Main | orchestrator"
// rows of a plan's agent usage log. The harness reports sub-agent usage when a run ends, but the
// Main Session cannot see its own; its transcript (one JSONL file per session, a new one after
// every /clear) records the API usage of each reply, so the figures can be summed afterwards.
//
// Usage: node scripts/session-usage.mjs [session-id-prefix ...] [--dir <transcript dir>]
// Without a prefix, every session in the directory is listed (oldest first).
// Default dir: ~/.claude/projects/<working directory with ':', '\', '/', '_' and '.' replaced by '-'>.
//
// Figures (Main Session only; sub-agent transcripts are separate files and not included):
// - Requests: API calls (one assistant message id each; a reply split over several lines counts once).
// - Tool calls: tool_use blocks the Main Session issued.
// - Active: time the Main Session was working, i.e. generating a reply or waiting on its own tool
//   call. A gap that ends in anything other than an assistant reply or a tool result (a human prompt,
//   a sub-agent notification or report, a system note) is idle and left out; so background sub-agent
//   runs are not counted here (they have their own rows). Time on a permission prompt counts.
// - Output / Fresh input (input + cache writes) / Cache read: summed over requests. Cache reads
//   dominate because every request re-reads the conversation from cache.
// - Time breakdown (for the "Time & Token Usage" section of a Slice Retrospective): wall time split into Main Session
//   active, waiting on the human (gaps ending in a human prompt) and waiting on background work
//   (other idle gaps: sub-agent runs, background commands); time per tool; the five longest tool calls.
//   An AskUserQuestion call counts as waiting on the human. Labels are the tool call's description
//   (or file / pattern), never the command text, because the output is committed into Slice Retrospectives.
//   A background command returns at once, so its run time shows up as background waiting, not here.

import { readFileSync, readdirSync } from 'node:fs'
import { homedir } from 'node:os'
import { join } from 'node:path'

function parseArgs(argv) {
  const prefixes = []
  let dir
  for (let i = 0; i < argv.length; i++) {
    if (argv[i] === '--dir') dir = argv[++i]
    else prefixes.push(argv[i])
  }
  dir ??= join(homedir(), '.claude', 'projects', process.cwd().replace(/[:\\/_.]/g, '-'))
  return { prefixes, dir }
}

function readRecords(file) {
  return readFileSync(file, 'utf8')
    .split('\n')
    .filter((line) => line.trim() !== '')
    .flatMap((line) => {
      // The last line of a live session's transcript may be half-written.
      try {
        return [JSON.parse(line)]
      } catch {
        return []
      }
    })
}

const QUESTION_TOOL = 'AskUserQuestion'

const isHumanPrompt = (r) => r.type === 'user' && r.origin?.kind === 'human'
const isToolResult = (r) =>
  r.type === 'user' && Array.isArray(r.message?.content) && r.message.content.some((b) => b.type === 'tool_result')

function summarise(records) {
  const requests = new Map()
  const toolIds = new Set()
  const models = new Set()
  const branches = new Set()
  const times = []
  const toolStarts = new Map()
  const toolRuns = []
  let firstPrompt = ''

  for (const r of records) {
    if (r.isSidechain) continue
    if (r.gitBranch) branches.add(r.gitBranch)
    if (r.timestamp && (r.type === 'assistant' || r.type === 'user')) {
      // A question tool waits on the human, so the gap it ends is human waiting, not Main Session work.
      const answersQuestion = isToolResult(r) && r.message.content.some((b) => toolStarts.get(b.tool_use_id)?.name === QUESTION_TOOL)
      times.push({
        t: Date.parse(r.timestamp),
        working: (r.type === 'assistant' || isToolResult(r)) && !answersQuestion,
        human: isHumanPrompt(r) || answersQuestion,
      })
    }
    if (isToolResult(r) && r.timestamp) {
      for (const block of r.message.content.filter((b) => b.type === 'tool_result')) {
        const start = toolStarts.get(block.tool_use_id)
        if (start) toolRuns.push({ ...start, ms: Date.parse(r.timestamp) - start.t })
      }
    }
    if (!firstPrompt && isHumanPrompt(r)) {
      const c = r.message?.content ?? ''
      firstPrompt = (typeof c === 'string' ? c : (c.find((b) => b.type === 'text')?.text ?? '')).trim()
    }
    if (r.type !== 'assistant' || !r.message?.usage) continue
    const m = r.message
    if (m.model && m.model !== '<synthetic>') models.add(m.model)
    requests.set(m.id ?? r.requestId, m.usage)
    for (const block of Array.isArray(m.content) ? m.content : []) {
      if (block.type !== 'tool_use') continue
      toolIds.add(block.id)
      if (r.timestamp) {
        // Never the raw command text: these lines are committed, and a command may carry a secret.
        const label = block.input?.description ?? block.input?.file_path ?? block.input?.pattern ?? '(no description)'
        toolStarts.set(block.id, { name: block.name, label: String(label), t: Date.parse(r.timestamp) })
      }
    }
  }

  times.sort((a, b) => a.t - b.t)
  let activeMs = 0
  let humanWaitMs = 0
  let backgroundWaitMs = 0
  for (let i = 1; i < times.length; i++) {
    const gap = times[i].t - times[i - 1].t
    if (times[i].working) activeMs += gap
    else if (times[i].human) humanWaitMs += gap
    else backgroundWaitMs += gap
  }

  const perTool = new Map()
  for (const run of toolRuns) {
    const entry = perTool.get(run.name) ?? { calls: 0, ms: 0 }
    entry.calls += 1
    entry.ms += run.ms
    perTool.set(run.name, entry)
  }

  const totals = { output: 0, fresh: 0, cacheRead: 0 }
  for (const u of requests.values()) {
    totals.output += u.output_tokens ?? 0
    totals.fresh += (u.input_tokens ?? 0) + (u.cache_creation_input_tokens ?? 0)
    totals.cacheRead += u.cache_read_input_tokens ?? 0
  }

  return {
    start: times[0]?.t,
    end: times.at(-1)?.t,
    activeMs,
    humanWaitMs,
    backgroundWaitMs,
    perTool: [...perTool].sort((a, b) => b[1].ms - a[1].ms),
    longest: [...toolRuns].sort((a, b) => b.ms - a.ms).slice(0, 5),
    requests: requests.size,
    toolCalls: toolIds.size,
    models: [...models],
    branches: [...branches].filter((b) => b !== 'HEAD'),
    firstPrompt,
    ...totals,
  }
}

const fmtInt = (n) => n.toLocaleString('en-US')

function fmtDuration(ms) {
  const s = Math.round(ms / 1000)
  const h = Math.floor(s / 3600)
  const m = Math.floor((s % 3600) / 60)
  return h > 0 ? `${h} h ${m} min` : `${m} min ${s % 60} s`
}

const fmtTime = (t) => (t === undefined ? '?' : new Date(t).toISOString().slice(0, 16).replace('T', ' ') + 'Z')

function main() {
  const { prefixes, dir } = parseArgs(process.argv.slice(2))
  const files = readdirSync(dir).filter(
    (f) => f.endsWith('.jsonl') && (prefixes.length === 0 || prefixes.some((p) => f.startsWith(p))),
  )
  if (files.length === 0) {
    console.error(`No matching session transcripts in ${dir}`)
    process.exit(1)
  }

  const sessions = files
    .map((f) => ({ id: f.replace('.jsonl', ''), ...summarise(readRecords(join(dir, f))) }))
    .filter((s) => s.requests > 0)
    .sort((a, b) => (a.start ?? 0) - (b.start ?? 0))

  for (const s of sessions) {
    console.log(`Session ${s.id}  ${fmtTime(s.start)} → ${fmtTime(s.end)} (wall ${fmtDuration(s.end - s.start)})`)
    console.log(`  First prompt: ${s.firstPrompt.replace(/\s+/g, ' ').slice(0, 100)}`)
    console.log(`  Branches: ${s.branches.join(', ') || '-'}`)
    console.log(`  Models: ${s.models.join(', ') || '-'}`)
    console.log(
      `  Active ${fmtDuration(s.activeMs)} | ${s.requests} requests | ${s.toolCalls} tool calls | ` +
        `output ${fmtInt(s.output)} | fresh input ${fmtInt(s.fresh)} | cache read ${fmtInt(s.cacheRead)}`,
    )
    console.log(
      `  Wall split: active ${fmtDuration(s.activeMs)} | waiting on the human ${fmtDuration(s.humanWaitMs)} | ` +
        `waiting on background work ${fmtDuration(s.backgroundWaitMs)}`,
    )
    console.log(`  Time per tool: ${s.perTool.map(([name, e]) => `${name} ${e.calls}× ${fmtDuration(e.ms)}`).join(' | ') || '-'}`)
    for (const run of s.longest) {
      console.log(`    ${fmtDuration(run.ms).padStart(12)}  ${run.name}: ${run.label.replace(/\s+/g, ' ').slice(0, 90)}`)
    }
  }
}

main()
