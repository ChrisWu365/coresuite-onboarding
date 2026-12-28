import { z } from 'zod'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { candidateSchema, payRateProblem } from './candidate-form-schema'

/** The invitation's rules for what can be corrected; an empty pay rate or start date leaves the stored one (AC-46.15). */
export const correctDetailsSchema = candidateSchema.pick({ fullName: true, email: true, positionTitle: true }).extend({
  payRate: z.string().superRefine((value, context) => {
    const message = value.trim() ? payRateProblem(value) : undefined
    if (message) context.addIssue({ code: 'custom', message })
  }),
  startDate: z.string().refine((value) => !value || isIsoDate(value), 'Enter a valid date.'),
})
export type CorrectDetailsValues = z.infer<typeof correctDetailsSchema>
