const isoDatePattern = /^(\d{4})-(\d{2})-(\d{2})$/

/**
 * True for a real calendar date written exactly as YYYY-MM-DD. `Date.parse` is not enough: it accepts
 * 2026-02-30 (rolls over) and 2026-2-3 (non-ISO fallback), so the UTC round trip is compared back.
 */
export function isIsoDate(value: string): boolean {
  const match = isoDatePattern.exec(value)
  if (!match) return false
  const [year, month, day] = [Number(match[1]), Number(match[2]), Number(match[3])]
  // Date.UTC would map years 0-99 to 1900-1999; setUTCFullYear keeps the real year (0000 is a proleptic leap year).
  const date = new Date(0)
  date.setUTCFullYear(year, month - 1, day)
  return date.getUTCFullYear() === year && date.getUTCMonth() === month - 1 && date.getUTCDate() === day
}

/** Zod refinement for a date-only string; an empty value passes so optional fields can use it as is. */
export function validIsoDate(message = 'Enter a valid date.') {
  return [(value: string) => !value || isIsoDate(value), message] as const
}
