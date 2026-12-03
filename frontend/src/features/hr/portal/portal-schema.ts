import { z } from 'zod'
import { dateOfBirthProblem } from '@/features/hr/shared/date-of-birth'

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
