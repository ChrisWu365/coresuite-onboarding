import { describe, expect, it } from 'vitest'
import { completeOnboarding, emptyOnboarding } from '@/test/onboarding'
import { followUpPhrase, followUpQuestions } from './onboarding-labels'

describe('health follow-up helpers', () => {
  it('AC-28.3 followUpQuestions returns the flagged questions in wizard order, none without health', () => {
    expect(followUpQuestions(completeOnboarding.health).map((question) => question.topic)).toEqual(['allergies', 'manual lifting'])
    expect(followUpQuestions(emptyOnboarding.health)).toEqual([])
  })

  it.each([
    [1, 'answer needs'],
    [2, 'answers need'],
  ])('AC-28.3 followUpPhrase(%i) = %s', (count, expected) => {
    expect(followUpPhrase(count)).toBe(expected)
  })
})
