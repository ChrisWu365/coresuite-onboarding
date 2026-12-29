import { z } from 'zod'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { nzToday } from '@/features/hr/shared/nz-today'
import { isTooFarAhead, isTooFarBack, isVisaStatus, visaDateTooFarMessage } from '@/features/hr/shared/visa-date'
import type { components } from '@/api/schema'

export type RightToWorkFormValues = { workRightsStatus: components['schemas']['WorkRightsStatus'] | ''; visaExpiryDate: string }

function dateProblem(date: string, unchanged: boolean): string | undefined {
  if (!date) return 'Visa expiry date is required.'
  if (!isIsoDate(date)) return 'Enter a valid date.'
  // AC-56.7: what is already stored may be saved again, however old it is.
  if (unchanged) return undefined
  const today = nzToday()
  return isTooFarAhead(date, today) || isTooFarBack(date, today) ? visaDateTooFarMessage : undefined
}

/** The same rules and texts as the server, which stays the authority. `stored` is what the dialog opened with. */
export const rightToWorkFormSchema = (stored: RightToWorkFormValues) =>
  z
    .object({
      workRightsStatus: z.enum(['', 'NzCitizen', 'AuCitizen', 'NzResident', 'WorkVisa', 'StudentVisa']),
      visaExpiryDate: z.string(),
    })
    .superRefine((value, context) => {
      if (!value.workRightsStatus) {
        context.addIssue({ code: 'custom', path: ['workRightsStatus'], message: 'Choose the right to work status.' })
        return
      }
      if (!isVisaStatus(value.workRightsStatus)) return
      const unchanged = value.workRightsStatus === stored.workRightsStatus && value.visaExpiryDate === stored.visaExpiryDate
      const message = dateProblem(value.visaExpiryDate, unchanged)
      if (message) context.addIssue({ code: 'custom', path: ['visaExpiryDate'], message })
    })
