import type { HealthQuestionKey } from '@/features/hr/shared/onboarding-labels'

/**
 * Whether HR should look at an answer: illness, skin condition or allergy answered yes, or fitness for chiller work or
 * manual lifting answered no. Mirrors `HealthDeclarations.NeedsFollowUp` in the Hr module
 * (`backend/src/Modules/CoreSuite.Modules.Hr/Candidates/HealthDeclarations.cs`); the server computes the admin's flag.
 */
export function needsFollowUp(question: HealthQuestionKey, yes: boolean): boolean {
  return question === 'chillerFitness' || question === 'manualLifting' ? !yes : yes
}
