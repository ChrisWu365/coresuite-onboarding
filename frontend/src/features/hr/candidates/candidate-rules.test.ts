import { describe, expect, it } from 'vitest'
import type { CandidateStatus } from './candidates-api'
import { canRegenerate, nextStep, onboardingProgress } from './candidate-rules'

const none = { convertedEmployeeId: null }

describe('canRegenerate', () => {
  it.each<[CandidateStatus, boolean]>([
    ['Invited', true],
    ['ContractReady', true],
    ['ContractSigned', true],
    ['DetailsSubmitted', false],
    ['PendingReview', false],
    ['ReadyForActivation', false],
    ['Active', false],
    ['Closed', false],
  ])('AC-22.16 %s offers Regenerate link: %s', (status, expected) => {
    expect(canRegenerate({ status, ...none })).toBe(expected)
  })
})

describe('nextStep', () => {
  it.each<[CandidateStatus, string, boolean]>([
    ['Invited', 'Waiting for details', false],
    ['DetailsSubmitted', 'Processing', false],
    ['PendingReview', 'Review details', true],
    ['ContractReady', 'Waiting for signature', false],
    ['ContractSigned', 'Waiting for H&S induction', false],
    ['ReadyForActivation', 'Activate worker', true],
    ['Active', 'Done', false],
    ['Closed', 'Closed', false],
  ])('AC-22.13 %s reads "%s" (accent: %s)', (status, label, accent) => {
    expect(nextStep({ status, linkExpired: false })).toEqual({ label, accent })
  })

  it('AC-47.13 an expired link the candidate still needs reads "Send a new link", as work for HR', () => {
    expect(nextStep({ status: 'Invited', linkExpired: true })).toEqual({ label: 'Send a new link', accent: true })
  })
})

describe('onboardingProgress', () => {
  const states = (status: CandidateStatus, review = true) => onboardingProgress(status, review)?.map((s) => s.state)
  const labels = ['Invited', 'Details', 'Review', 'Agreement', 'Signed', 'Induction', 'Activated']

  it('AC-22.17 has seven steps in order', () => {
    expect(onboardingProgress('Invited', true)?.map((s) => s.label)).toEqual(labels)
  })

  it.each<[CandidateStatus, number]>([
    ['Invited', 1],
    ['PendingReview', 2],
    ['ContractReady', 4],
    ['ContractSigned', 5],
    ['ReadyForActivation', 6],
  ])('AC-22.17 %s waits on step %i: earlier steps are done, later ones upcoming', (status, current) => {
    const result = states(status)!
    expect(result.filter((s) => s === 'current')).toHaveLength(1)
    expect(result[current]).toBe('current')
    expect(result.slice(0, current).every((s) => s === 'done')).toBe(true)
    expect(result.slice(current + 1).every((s) => s === 'upcoming')).toBe(true)
  })

  it('AC-22.17 an Active candidate has every step done', () => {
    expect(states('Active')).toEqual(Array(7).fill('done'))
  })

  it('AC-22.17 a Closed candidate has no progress bar', () => {
    expect(onboardingProgress('Closed', true)).toBeNull()
  })

  it('AC-22.17 when review was not required, Review reads "Review skipped" and is never done', () => {
    const steps = onboardingProgress('Active', false)!
    expect(steps[2]).toEqual({ label: 'Review skipped', state: 'skipped' })
    expect(steps.filter((s) => s.state === 'done')).toHaveLength(6)
    expect(onboardingProgress('ContractReady', false)![2]!.state).toBe('skipped')
  })

  it('AC-22.17 submitted details without a review wait on the agreement, with a review on the review', () => {
    expect(states('DetailsSubmitted', true)![2]).toBe('current')
    expect(states('DetailsSubmitted', false)![3]).toBe('current')
  })
})
