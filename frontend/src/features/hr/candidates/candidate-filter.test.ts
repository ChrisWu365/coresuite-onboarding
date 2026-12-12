import { describe, expect, it } from 'vitest'
import type { Candidate } from './candidates-api'
import { filterCandidates } from './candidate-filter'

const make = (name: string, status: Candidate['status'], over: Partial<Candidate> = {}): Candidate => ({
  id: name,
  fullName: name,
  email: `${name.toLowerCase()}@example.com`,
  positionTitle: 'Chef',
  status,
  tokenExpiresAt: '2026-12-10T00:00:00Z',
  submittedAt: null,
  createdAt: '2026-12-01T00:00:00Z',
  ...over,
})
const people = [make('Ann', 'PendingReview'), make('Bo', 'PendingReview', { positionTitle: 'Driver' }), make('Cat', 'Invited'), make('Dee', 'Active')]

describe('filterCandidates', () => {
  it('AC-22.12 All shows everyone, a status tab only its own, in the server order', () => {
    expect(filterCandidates(people, { status: undefined, search: '' }).rows).toHaveLength(4)
    expect(filterCandidates(people, { status: 'PendingReview', search: '' }).rows.map((c) => c.fullName)).toEqual(['Ann', 'Bo'])
  })

  it('AC-22.12 counts every status from the one list and follow the search', () => {
    expect(filterCandidates(people, { status: undefined, search: '' }).counts).toMatchObject({ all: 4, PendingReview: 2, Invited: 1, Active: 1, Rejected: 0 })
    const searched = filterCandidates(people, { status: undefined, search: ' driver ' })
    expect(searched.rows.map((c) => c.fullName)).toEqual(['Bo'])
    expect(searched.counts).toMatchObject({ all: 1, PendingReview: 1, Invited: 0 })
    expect(filterCandidates(people, { status: 'Invited', search: 'cat@' }).rows.map((c) => c.fullName)).toEqual(['Cat'])
  })
})
