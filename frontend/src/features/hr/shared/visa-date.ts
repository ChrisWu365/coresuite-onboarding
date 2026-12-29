import type { components } from '@/api/schema'

export const visaDateTooFarMessage = 'Check the year: the date must be within 10 years of today.'

/** Only a work or student visa has an expiry date. */
export const isVisaStatus = (status: string | null | undefined): status is Extract<components['schemas']['WorkRightsStatus'], 'WorkVisa' | 'StudentVisa'> =>
  status === 'WorkVisa' || status === 'StudentVisa'

const MAX_YEARS = 10

/** The same day `years` later (or earlier). 29 February of a year without one becomes 28 February, as `DateOnly.AddYears` does on the server. */
export function shiftYears(isoDate: string, years: number): string {
  const [year, month, day] = isoDate.split('-').map(Number) as [number, number, number]
  const lastOfMonth = new Date(Date.UTC(year + years, month, 0)).getUTCDate()
  return `${year + years}-${String(month).padStart(2, '0')}-${String(Math.min(day, lastOfMonth)).padStart(2, '0')}`
}

/** AC-56.4: more than 10 years after today is a typing error. ISO dates compare as text. */
export const isTooFarAhead = (isoDate: string, today: string) => isoDate > shiftYears(today, MAX_YEARS)

/** The same for the past, which only HR may enter. */
export const isTooFarBack = (isoDate: string, today: string) => isoDate < shiftYears(today, -MAX_YEARS)
