import { describe, expect, it } from 'vitest'
import { focusName, viewQuery } from './candidate-filter'

describe('candidate view', () => {
  it('AC-47.11 asks for the tab the view names, In progress by default', () => {
    expect([{}, { tab: 'needs-you' as const }, { tab: 'waiting' as const }, { tab: 'finished' as const }].map((view) => viewQuery(view))).toEqual([
      { tab: 'InProgress' },
      { tab: 'NeedsYou' },
      { tab: 'WaitingOnCandidate' },
      { tab: 'Finished' },
    ])
  })

  it('AC-47.7 AC-47.14 a task wins over a status, and a status over a tab', () => {
    expect(viewQuery({ task: 'link-expired', status: 'Active', tab: 'finished' })).toEqual({ linkExpired: true })
    expect(viewQuery({ status: 'Invited', tab: 'finished' })).toEqual({ status: 'Invited' })
    expect(focusName({ task: 'link-expired', status: 'Active' })).toBe('Onboarding link expired')
    expect(focusName({ status: 'PendingReview' })).toBe('Pending review')
    expect(focusName({ tab: 'waiting' })).toBeUndefined()
  })
})
