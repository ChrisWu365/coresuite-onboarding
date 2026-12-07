import type { PortalStep } from './portal-api'

export type WizardStep = PortalStep | 'Review'

/** The wizard's steps in order; the last one only reviews and submits. */
export const wizardSteps: readonly { key: WizardStep; label: string }[] = [
  { key: 'Identity', label: 'Your details' },
  { key: 'RightToWork', label: 'Right to work' },
  { key: 'TaxAndBank', label: 'Tax and bank' },
  { key: 'Health', label: 'Health' },
  { key: 'Review', label: 'Review and submit' },
]

/** The step the wizard opens at (AC-10.4): the first one the server does not list as complete, else the review. */
export function firstIncompleteStep(completed: readonly PortalStep[]): WizardStep {
  return wizardSteps.find((step) => step.key === 'Review' || !completed.includes(step.key))!.key
}

const fieldSteps: Record<string, WizardStep> = {
  legalFirstName: 'Identity',
  legalMiddleName: 'Identity',
  legalLastName: 'Identity',
  dateOfBirth: 'Identity',
  address: 'Identity',
  phone: 'Identity',
  emergencyContactName: 'Identity',
  emergencyContactRelationship: 'Identity',
  emergencyContactPhone: 'Identity',
  workRightsStatus: 'RightToWork',
  visaExpiryDate: 'RightToWork',
  rightToWorkDocument: 'RightToWork',
  irdNumber: 'TaxAndBank',
  taxCode: 'TaxAndBank',
  kiwiSaverStatus: 'TaxAndBank',
  kiwiSaverRate: 'TaxAndBank',
  bankAccount: 'TaxAndBank',
  health: 'Health',
}

/** The step that owns the field a submit error names, if any. */
export const stepOfField = (field: string | undefined): WizardStep | undefined => (field ? fieldSteps[field] : undefined)
