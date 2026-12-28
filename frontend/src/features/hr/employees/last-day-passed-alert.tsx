import { Alert } from '@/components/ui/alert'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { nzToday } from '@/features/hr/shared/nz-today'
import type { EmployeeDetail } from './employees-api'

/** AC-46.34: offboarding stays open after the last day until someone acts. On the last day itself nothing shows. */
export function LastDayPassedAlert({ employee: e }: Readonly<{ employee: EmployeeDetail }>) {
  if (e.lifecycleStatus !== 'OffboardingInProgress' || !e.offboardingDate || e.offboardingDate >= nzToday()) return null
  return (
    <Alert tone="warning" title="The last day has passed">
      {`${e.fullName}’s last day was ${formatDate(e.offboardingDate)}. Complete the offboarding, change the last day or cancel it.`}
    </Alert>
  )
}
