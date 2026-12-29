import { vi } from 'vitest'
import type { Employee } from '@/api/employees-list-api'
import type { Candidate } from '@/features/hr/candidates/candidates-api'

const PAGE_SIZE = 50

function pageOf<Item, Counts>(matches: Item[], url: URL, counts: Counts) {
  const page = Number(url.searchParams.get('page') ?? 1)
  return { items: matches.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE), totalCount: matches.length, page, pageSize: PAGE_SIZE, counts }
}

/** The server's search: a part of the name or position, or a whole email address. */
function found<Item extends { fullName: string; positionTitle: string; email: string }>(items: Item[], url: URL) {
  const term = (url.searchParams.get('search') ?? '').trim().toLowerCase()
  return term ? items.filter((i) => `${i.fullName}\n${i.positionTitle}`.toLowerCase().includes(term) || i.email.toLowerCase() === term) : items
}

function ordered<Item extends { fullName: string }>(items: Item[], url: URL) {
  const sort = url.searchParams.get('sort')
  if (sort === 'Name') return [...items].sort((a, b) => a.fullName.localeCompare(b.fullName))
  return sort === 'Oldest' ? [...items].reverse() : items
}

/** `GET api/admin/employees` as the real API answers it; `task` is not worked out, so pass the task's people. */
export function employeePage(employees: Employee[], url: URL) {
  const query = url.searchParams
  const siteId = query.get('siteId')
  const base = found(employees, url)
    .filter((e) => !siteId || e.activeSites.some((s) => s.siteId === siteId))
    .filter((e) => query.get('withoutSite') !== 'true' || e.activeSites.length === 0)
  const status = query.get('lifecycleStatus')
  const current = (e: Employee) => e.lifecycleStatus !== 'Inactive'
  const count = (wanted: Employee['lifecycleStatus']) => base.filter((e) => e.lifecycleStatus === wanted).length
  const matches = base.filter((e) => (!status || e.lifecycleStatus === status) && (query.get('currentOnly') !== 'true' || current(e)))
  return pageOf(ordered(matches, url), url, {
    current: base.filter((e) => current(e)).length,
    active: count('Active'),
    onboardingInProgress: count('OnboardingInProgress'),
    offboardingInProgress: count('OffboardingInProgress'),
    inactive: count('Inactive'),
  })
}

const inTab: Record<string, (c: Candidate) => boolean> = {
  InProgress: (c) => c.stage !== 'Finished',
  NeedsYou: (c) => c.stage === 'NeedsYou',
  WaitingOnCandidate: (c) => c.stage === 'WaitingOnCandidate',
  Finished: (c) => c.stage === 'Finished',
}

/** `GET api/admin/candidates` as the real API answers it. */
export function candidatePage(candidates: Candidate[], url: URL) {
  const query = url.searchParams
  const base = found(candidates, url).filter((c) => query.get('linkExpired') !== 'true' || c.linkExpired)
  const status = query.get('status')
  const tab = query.get('tab')
  const count = (wanted: string) => base.filter((c) => inTab[wanted]!(c)).length
  const matches = base.filter((c) => (!status || c.status === status) && (!tab || inTab[tab]!(c)))
  return pageOf(ordered(matches, url), url, {
    inProgress: count('InProgress'),
    needsYou: count('NeedsYou'),
    waitingOnCandidate: count('WaitingOnCandidate'),
    finished: count('Finished'),
  })
}

/** For a mock that answers nothing for every path: the two paged lists need an empty page, everything else an empty array. */
export function emptyBody(path: string): unknown {
  const url = new URL(path, 'https://app.test')
  if (url.pathname === '/api/admin/employees') return employeePage([], url)
  if (url.pathname === '/api/admin/candidates') return candidatePage([], url)
  return []
}

/** Holds every later request until the returned function is called. Call it after the mock is set up. */
export function holdRequests(): () => void {
  const answer = vi.mocked(fetch).getMockImplementation()!
  let release = () => {}
  const held = new Promise<void>((resolve) => (release = resolve))
  vi.mocked(fetch).mockImplementation(async (input, init) => {
    await held
    return answer(input, init)
  })
  return release
}
