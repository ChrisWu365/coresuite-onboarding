import { describe, expect, it } from 'vitest'
import type { Candidate } from './candidates-api'
import { filterCandidates, focusName } from './candidate-filter'

const make = (name: string, status: Candidate['status'], stage: Candidate['stage'], over: Partial<Candidate> = {}): Candidate => ({
  id: name,
  fullName: name,
  email: `${name.toLowerCase()}@example.com`,
  positionTitle: 'Chef',
  status,
  stage,
  linkExpired: false,
  tokenExpiresAt: '2026-12-10T00:00:00Z',
  submittedAt: null,
  createdAt: '2026-12-01T00:00:00Z',
  ...over,
})
const people = [
  make('Ann', 'PendingReview', 'NeedsYou'),
  make('Bo', 'Invited', 'NeedsYou', { positionTitle: 'Driver', linkExpired: true }),
  make('Cat', 'Invited', 'WaitingOnCandidate'),
  make('Dee', 'Active', 'Finished'),
  make('Eve', 'Closed', 'Finished'),
]
const names = (view: Parameters<typeof filterCandidates>[1], search = '') => filterCandidates(people, view, search).rows.map((c) => c.fullName)

describe('filterCandidates', () => {
  it('AC-47.11 AC-47.12 the four tabs follow the stage the server sent, in its order', () => {
    expect(names({})).toEqual(['Ann', 'Bo', 'Cat'])
    expect(names({ tab: 'needs-you' })).toEqual(['Ann', 'Bo'])
    expect(names({ tab: 'waiting' })).toEqual(['Cat'])
    expect(names({ tab: 'finished' })).toEqual(['Dee', 'Eve'])
  })

  it('AC-47.15 the tab counts follow the search', () => {
    expect(filterCandidates(people, {}, '').counts).toEqual({ 'in-progress': 3, 'needs-you': 2, waiting: 1, finished: 2 })
    expect(filterCandidates(people, {}, ' driver ').counts).toEqual({ 'in-progress': 1, 'needs-you': 1, waiting: 0, finished: 0 })
    expect(names({ tab: 'waiting' }, 'cat@')).toEqual(['Cat'])
  })

  it('AC-47.7 AC-47.14 a task wins over a status, and a status over a tab', () => {
    expect(names({ task: 'link-expired', status: 'Active', tab: 'finished' })).toEqual(['Bo'])
    expect(names({ status: 'Invited', tab: 'finished' })).toEqual(['Bo', 'Cat'])
    expect(focusName({ task: 'link-expired', status: 'Active' })).toBe('Onboarding link expired')
    expect(focusName({ status: 'PendingReview' })).toBe('Pending review')
    expect(focusName({ tab: 'waiting' })).toBeUndefined()
  })
})
