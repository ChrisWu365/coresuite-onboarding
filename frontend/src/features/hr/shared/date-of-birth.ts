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
