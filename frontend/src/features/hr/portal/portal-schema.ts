import { z } from 'zod'
import { isIsoDate } from '@/features/hr/shared/iso-date'

const maxAgeYears = 120

// The server validates against the UTC date, so the client does too (not the browser's local date).
function isoDate(date: Date): string {
  return date.toISOString().slice(0, 10)
}

/** Mirrors the server: a date in the past, and not more than 120 years ago. ISO dates compare as text. */
export function dateOfBirthProblem(value: string, today = new Date()): string | undefined {
  const oldest = new Date(today)
  oldest.setUTCFullYear(today.getUTCFullYear() - maxAgeYears)
  if (!isIsoDate(value)) return 'Enter a valid date.'
  if (value >= isoDate(today)) return 'Date of birth must be in the past.'
  if (value < isoDate(oldest)) return 'Date of birth must be within the last 120 years.'
  return undefined
}

const required = (label: string, max: number) =>
  z.string().trim().min(1, `${label} is required.`).max(max, `${label} must be ${max} characters or fewer.`)

// Same required fields and length limits as the server validator; the server stays the authority.
export const portalSchema = z.object({
  dateOfBirth: z
    .string()
    .trim()
    .min(1, 'Date of birth is required.')
    .superRefine((value, context) => {
      const problem = dateOfBirthProblem(value)
      if (problem) context.addIssue({ code: 'custom', message: problem })
    }),
  phone: required('Phone', 50),
  address: required('Address', 500),
  emergencyContactName: required('Emergency contact name', 200),
  emergencyContactPhone: required('Emergency contact phone', 50),
  emergencyContactRelationship: required('Emergency contact relationship', 100),
})

export type PortalValues = z.infer<typeof portalSchema>
export const portalFields = Object.keys(portalSchema.shape) as (keyof PortalValues)[]
