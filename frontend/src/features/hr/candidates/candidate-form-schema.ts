import { z } from 'zod'
import { isIsoDate } from '@/features/hr/shared/iso-date'

/** NZD per hour: above 0, at most 1000 and at most two decimals (the server's rule). Returns the message, or undefined. */
export function payRateProblem(value: string): string | undefined {
  const text = value.trim()
  if (!text) return 'Pay rate is required.'
  if (!/^\d+(\.\d{1,2})?$/.test(text)) return 'Enter the pay rate as a number with at most 2 decimals.'
  if (Number(text) <= 0) return 'Pay rate must be greater than 0.'
  if (Number(text) > 1000) return 'Pay rate must be 1000 or less.'
  return undefined
}

// Mirrors the server rules for instant feedback; the server stays the authority (a start date before today is its 400)
// and its answers are mapped onto the fields.
export const candidateSchema = z.object({
  fullName: z.string().trim().min(1, 'Preferred name is required.').max(100, 'Preferred name must be 100 characters or fewer.'),
  email: z
    .string()
    .trim()
    .min(1, 'Email is required.')
    .max(320, 'Email must be 320 characters or fewer.')
    .refine((value) => !value || z.email().safeParse(value).success, 'Enter a valid email address.'),
  mobilePhone: z.string().trim().max(50, 'Mobile phone must be 50 characters or fewer.'),
  positionTitle: z.string().trim().min(1, 'Job role is required.').max(200, 'Job role must be 200 characters or fewer.'),
  payRate: z.string().superRefine((value, context) => {
    const message = payRateProblem(value)
    if (message) context.addIssue({ code: 'custom', message })
  }),
  startDate: z
    .string()
    .trim()
    .min(1, 'Start date is required.')
    .refine((value) => !value || isIsoDate(value), 'Enter a valid date.'),
  contractTemplateId: z.string(),
  requireReviewBeforeContract: z.boolean(),
  sendEmail: z.boolean(),
})
/** Without `pay.read` the form has no pay rate field (AC-31.20), so nothing is checked for it. */
export const candidateSchemaWithoutPay = candidateSchema.extend({ payRate: z.string() })
export type CandidateFormValues = z.infer<typeof candidateSchema>
export const candidateTextFields = ['fullName', 'email', 'mobilePhone', 'positionTitle', 'payRate', 'startDate'] as const
