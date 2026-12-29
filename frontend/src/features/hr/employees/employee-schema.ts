import { z } from 'zod'
import { validIsoDate } from '@/features/hr/shared/iso-date'
import { dateOfBirthProblem } from '@/features/hr/shared/date-of-birth'
import type { EmployeeDetail, EmployeeUpdate } from './employees-api'

const required = (label: string, max: number) =>
  z.string().trim().min(1, `${label} is required.`).max(max, `${label} must be ${max} characters or fewer.`)
const optional = (label: string, max: number) =>
  z.string().trim().max(max, `${label} must be ${max} characters or fewer.`)

// Same required fields and length limits as the server validator; the server stays the authority.
export const employeeSchema = z.object({
  fullName: required('Full name', 200),
  email: required('Email', 320).refine((value) => !value || z.email().safeParse(value).success, 'Enter a valid email address.'),
  positionTitle: required('Position title', 200),
  startDate: z.string().refine(...validIsoDate()),
  dateOfBirth: z.string().superRefine((value, context) => {
    const problem = value ? dateOfBirthProblem(value) : undefined
    if (problem) context.addIssue({ code: 'custom', message: problem })
  }),
  phone: optional('Phone', 50),
  address: optional('Address', 500),
  emergencyContactName: optional('Emergency contact name', 200),
  emergencyContactPhone: optional('Emergency contact phone', 50),
  emergencyContactRelationship: optional('Emergency contact relationship', 100),
})

export type EmployeeValues = z.infer<typeof employeeSchema>
/** For an email the member cannot change (AC-35.18): a format complaint would block every other field, and the server decides. */
export const lockedEmailSchema = employeeSchema.extend({ email: z.string() })
export const employeeFields = Object.keys(employeeSchema.shape) as (keyof EmployeeValues)[]

/** Date of birth and address are not on the detail (AC-41.1): the form takes them from the personal details it loaded on open (AC-41.4). */
export function toDefaults(employee: EmployeeDetail, personal?: Readonly<{ dateOfBirth: string | null; address: string | null }> | null): EmployeeValues {
  return {
    fullName: employee.fullName,
    email: employee.email,
    positionTitle: employee.positionTitle,
    startDate: employee.startDate ?? '',
    dateOfBirth: personal?.dateOfBirth ?? '',
    phone: employee.phone ?? '',
    address: personal?.address ?? '',
    emergencyContactName: employee.emergencyContactName ?? '',
    emergencyContactPhone: employee.emergencyContactPhone ?? '',
    emergencyContactRelationship: employee.emergencyContactRelationship ?? '',
  }
}

/**
 * Empty optional fields are sent as null: that clears them on the server.
 * AC-31.19: with `personalWithheld` the form never offered date of birth and address, so both are null and `keepPersonalDetails` tells the server to keep the stored values,
 * whatever the caller may read by then.
 */
export function toRequest(values: EmployeeValues, personalWithheld = false): EmployeeUpdate {
  const blankToNull = (value: string) => value.trim() || null
  return {
    fullName: values.fullName.trim(),
    email: values.email.trim(),
    positionTitle: values.positionTitle.trim(),
    startDate: blankToNull(values.startDate),
    dateOfBirth: personalWithheld ? null : blankToNull(values.dateOfBirth),
    phone: blankToNull(values.phone),
    address: personalWithheld ? null : blankToNull(values.address),
    emergencyContactName: blankToNull(values.emergencyContactName),
    emergencyContactPhone: blankToNull(values.emergencyContactPhone),
    emergencyContactRelationship: blankToNull(values.emergencyContactRelationship),
    keepPersonalDetails: personalWithheld,
  }
}
