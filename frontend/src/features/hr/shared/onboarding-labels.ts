import type { components } from '@/api/schema'

type Schemas = components['schemas']
export type WorkRightsStatus = Schemas['WorkRightsStatus']
export type KiwiSaverStatus = Schemas['KiwiSaverStatus']
export type HealthQuestionKey = keyof Schemas['HealthDetail']

export const workRightsOptions: readonly { value: WorkRightsStatus; label: string }[] = [
  { value: 'NzCitizen', label: 'New Zealand citizen' },
  { value: 'AuCitizen', label: 'Australian citizen' },
  { value: 'NzResident', label: 'New Zealand resident' },
  { value: 'WorkVisa', label: 'Work visa' },
  { value: 'StudentVisa', label: 'Student visa' },
]

export const kiwiSaverOptions: readonly { value: KiwiSaverStatus; label: string }[] = [
  { value: 'Enrolled', label: 'Enrolled in KiwiSaver' },
  { value: 'OptOut', label: 'Opted out' },
  { value: 'SavingsSuspension', label: 'Savings suspension' },
  { value: 'NotEligible', label: 'Not eligible' },
]

/** The five health declarations, in the order the wizard asks them; `topic` names one in a sentence ("Allergies and manual lifting"). */
export const healthQuestions: readonly { key: HealthQuestionKey; label: string; topic: string }[] = [
  { key: 'communicableIllness', label: 'Do you have a communicable illness or infectious disease?', topic: 'communicable illness' },
  { key: 'skinCondition', label: 'Do you have a skin condition that could affect food handling?', topic: 'skin condition' },
  { key: 'allergies', label: 'Do you have any allergies?', topic: 'allergies' },
  { key: 'chillerFitness', label: 'Are you fit to work in chiller or cold-storage areas?', topic: 'chiller fitness' },
  { key: 'manualLifting', label: 'Are you able to do manual lifting?', topic: 'manual lifting' },
]

export const labelOf = <T extends string>(options: readonly { value: T; label: string }[], value: T) =>
  options.find((option) => option.value === value)?.label ?? value

type Health = Schemas['OnboardingDetails']['health']

/** The questions the server flagged (`needsFollowUp`); the page never recomputes it. */
export const followUpQuestions = (health: Health) => healthQuestions.filter(({ key }) => health?.[key]?.needsFollowUp)

/** "answer needs" / "answers need": the noun and verb that agree with `count`, to continue with " follow-up". */
export const followUpPhrase = (count: number) => (count === 1 ? 'answer needs' : 'answers need')
