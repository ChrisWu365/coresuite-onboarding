import { describe, expect, it } from 'vitest'
import type { DashboardTask } from './dashboard-api'
import { namesText, relativeTime, startRange, taskNote } from './dashboard-format'

const now = Date.parse('2026-12-13T12:00:00Z')
const ago = (ms: number) => new Date(now - ms).toISOString()
const task = (patch: Partial<DashboardTask>): DashboardTask => ({ kind: 'ToReview', overdue: false, count: 1, names: [], subjectId: null, since: null, detail: null, ...patch })

describe('relativeTime', () => {
  it('AC-23.9 writes minutes, hours and days', () => {
    expect(relativeTime(ago(10_000), now)).toBe('now')
    expect(relativeTime(ago(5 * 60_000), now)).toBe('5m')
    expect(relativeTime(ago(2 * 3_600_000 + 1000), now)).toBe('2h')
    expect(relativeTime(ago(30 * 3_600_000), now)).toBe('1d')
    expect(relativeTime(ago(-60_000), now)).toBe('now')
  })
})

describe('namesText', () => {
  it('AC-23.6 lists the names, then "and N more" for the rest', () => {
    expect(namesText(['A', 'B'], 2)).toBe('A, B')
    expect(namesText(['A', 'B', 'C'], 7)).toBe('A, B, C and 4 more')
  })
})

describe('taskNote', () => {
  const day = 86_400_000
  it('AC-23.3 derives the age from since', () => {
    expect(taskNote(task({ kind: 'LinkExpired', since: ago(2 * day) }), now)).toBe('expired 2 days ago')
    expect(taskNote(task({ kind: 'LinkExpired', since: ago(day) }), now)).toBe('expired 1 day ago')
    expect(taskNote(task({ kind: 'LinkExpired', since: ago(1000) }), now)).toBe('expired today')
    expect(taskNote(task({ kind: 'ToReview', since: ago(4 * day) }), now)).toBe('oldest 4 days')
    expect(taskNote(task({ kind: 'ToReview', since: ago(1000) }), now)).toBe('oldest today')
  })

  it('AC-23.4 derives the sent age, and prefers the server detail', () => {
    expect(taskNote(task({ kind: 'ContractsAwaitingSignature', since: ago(6 * day) }), now)).toBe('sent 6 days ago')
    expect(taskNote(task({ kind: 'HsOutstanding', detail: 'Site induction v3', since: ago(day) }), now)).toBe('Site induction v3')
    expect(taskNote(task({ kind: 'ReadyToActivate', since: ago(day) }), now)).toBeUndefined()
  })
})

describe('taskNote for visas and emails', () => {
  it('AC-41.7 writes no expiry date for a visa task, with or without the server detail', () => {
    expect(taskNote(task({ kind: 'VisaExpired', detail: '2026-12-02' }), now)).toBeUndefined()
    expect(taskNote(task({ kind: 'VisaExpired', count: 2 }), now)).toBeUndefined()
    // AC-56.11: no date for the warning either; AC-56.16: "waiting since" for the missing right to work.
    expect(taskNote(task({ kind: 'VisaExpiresSoon', since: '2026-12-02T00:00:00Z' }), now)).toBeUndefined()
    expect(taskNote(task({ kind: 'RightToWorkMissing', since: '2026-12-02T00:00:00Z' }), now)).toBe('since 2 Dec 2026')
  })

  it('AC-23.4 labels the email kind, and shows no kind without it', () => {
    expect(taskNote(task({ kind: 'EmailFailed', detail: 'HsLink' }), now)).toBe('H&S link')
    expect(taskNote(task({ kind: 'EmailFailed', detail: 'OnboardingComplete' }), now)).toBe('Onboarding complete')
    expect(taskNote(task({ kind: 'EmailFailed', count: 2, since: ago(1000) }), now)).toBeUndefined()
  })
})

describe('startRange', () => {
  it('AC-23.1 writes one day, a range in one month and a range across months', () => {
    expect(startRange('2026-12-15', null)).toBe('Start 15 Dec')
    expect(startRange('2026-12-15', '2026-12-15')).toBe('Start 15 Dec')
    expect(startRange('2026-12-15', '2026-12-16')).toBe('Start 15–16 Dec')
    expect(startRange('2026-12-28', '2027-01-03')).toBe('Start 28 Dec – 3 Jan')
  })
})
