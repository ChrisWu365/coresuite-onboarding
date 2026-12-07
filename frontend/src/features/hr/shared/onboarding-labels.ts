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

/** The five health declarations, in the order the wizard asks them. */
export const healthQuestions: readonly { key: HealthQuestionKey; label: string }[] = [
  { key: 'communicableIllness', label: 'Do you have a communicable illness or infectious disease?' },
  { key: 'skinCondition', label: 'Do you have a skin condition that could affect food handling?' },
  { key: 'allergies', label: 'Do you have any allergies?' },
  { key: 'chillerFitness', label: 'Are you fit to work in chiller or cold-storage areas?' },
  { key: 'manualLifting', label: 'Are you able to do manual lifting?' },
]

export const labelOf = <T extends string>(options: readonly { value: T; label: string }[], value: T) =>
  options.find((option) => option.value === value)?.label ?? value
