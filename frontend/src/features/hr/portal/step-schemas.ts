import { z } from 'zod'
import { dateOfBirthProblem } from '@/features/hr/shared/date-of-birth'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { healthQuestions } from '@/features/hr/shared/onboarding-labels'
import { invalidBankAccountMessage, normalizeBankAccount } from './bank-account'
import { invalidIrdMessage, normalizeIrd } from './ird-number'
import { needsFollowUp } from './health'
import { kiwiSaverRates, taxCodes } from './tax-codes'

// Same required fields, limits and messages as the server validators; the server stays the authority.
const required = (label: string, max: number) =>
  z.string().trim().min(1, `${label} is required.`).max(max, `${label} must be ${max} characters or fewer.`)

/** Today's calendar date in New Zealand (the server's `WorkCalendar.Today`), as YYYY-MM-DD. */
export function nzToday(now = new Date()): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Pacific/Auckland' }).format(now)
}

export const identitySchema = z.object({
  legalFirstName: required('Legal first name', 100),
  legalMiddleName: z.string().trim().max(100, 'Middle name must be 100 characters or fewer.'),
  legalLastName: required('Legal last name', 100),
  dateOfBirth: z
    .string()
    .trim()
    .min(1, 'Date of birth is required.')
    .superRefine((value, context) => {
      const problem = dateOfBirthProblem(value)
      if (problem) context.addIssue({ code: 'custom', message: problem })
    }),
  address: required('Address', 500),
  phone: required('Mobile phone', 50),
  emergencyContactName: required('Emergency contact name', 200),
  emergencyContactRelationship: required('Emergency contact relationship', 100),
  emergencyContactPhone: required('Emergency contact phone', 50),
})
export type IdentityValues = z.infer<typeof identitySchema>
export const identityFields = Object.keys(identitySchema.shape) as (keyof IdentityValues)[]

export const rightToWorkSchema = z
  .object({
    status: z.enum(['NzCitizen', 'AuCitizen', 'NzResident', 'WorkVisa', 'StudentVisa'], 'Choose your right to work status.'),
    visaExpiryDate: z.string().trim(),
  })
  .superRefine((value, context) => {
    if (value.status !== 'WorkVisa' && value.status !== 'StudentVisa') return
    const message = visaExpiryProblem(value.visaExpiryDate)
    if (message) context.addIssue({ code: 'custom', path: ['visaExpiryDate'], message })
  })
export type RightToWorkValues = z.input<typeof rightToWorkSchema>
export const rightToWorkFields = ['status', 'visaExpiryDate'] as const

function visaExpiryProblem(value: string): string | undefined {
  if (!value) return 'Visa expiry date is required.'
  if (!isIsoDate(value)) return 'Enter a valid date.'
  return value < nzToday() ? 'Visa expiry date must be today or later.' : undefined
}

export const taxAndBankSchema = z
  .object({
    irdNumber: z.string().trim().min(1, 'IRD number is required.').refine((v) => !v || normalizeIrd(v) !== undefined, invalidIrdMessage),
    taxCode: z.enum(taxCodes, 'Choose a tax code from the list.'),
    kiwiSaverStatus: z.enum(['Enrolled', 'OptOut', 'SavingsSuspension', 'NotEligible'], 'Choose your KiwiSaver status.'),
    kiwiSaverRate: z.string(),
    bankAccount: z
      .string()
      .trim()
      .min(1, 'Bank account is required.')
      .refine((v) => !v || normalizeBankAccount(v) !== undefined, invalidBankAccountMessage),
  })
  .superRefine((value, context) => {
    const listed = (kiwiSaverRates as readonly string[]).includes(value.kiwiSaverRate)
    if (value.kiwiSaverStatus === 'Enrolled' && !listed) {
      context.addIssue({ code: 'custom', path: ['kiwiSaverRate'], message: 'Choose a contribution rate: 3, 3.5, 4, 6, 8 or 10 %.' })
    }
  })
export type TaxAndBankValues = z.input<typeof taxAndBankSchema>
export const taxAndBankFields = ['irdNumber', 'taxCode', 'kiwiSaverStatus', 'kiwiSaverRate', 'bankAccount'] as const

const answerSchema = z.object({ answer: z.enum(['yes', 'no', ''] as const), details: z.string() })
export const healthSchema = z
  .object({
    communicableIllness: answerSchema,
    skinCondition: answerSchema,
    allergies: answerSchema,
    chillerFitness: answerSchema,
    manualLifting: answerSchema,
  })
  .superRefine((value, context) => {
    for (const { key } of healthQuestions) {
      const { answer, details } = value[key]
      if (answer === '') context.addIssue({ code: 'custom', path: [key, 'answer'], message: 'Answer yes or no.' })
      else if (details.trim().length > 500) context.addIssue({ code: 'custom', path: [key, 'details'], message: 'Details must be at most 500 characters.' })
      else if (needsFollowUp(key, answer === 'yes') && details.trim() === '') {
        context.addIssue({ code: 'custom', path: [key, 'details'], message: 'Give details for this answer.' })
      }
    }
  })
export type HealthValues = z.input<typeof healthSchema>
export const healthFields = healthQuestions.flatMap(({ key }) => [`${key}.answer`, `${key}.details`] as const)
