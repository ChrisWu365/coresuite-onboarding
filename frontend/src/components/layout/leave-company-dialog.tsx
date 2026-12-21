import { leaveCompany } from '@/api/leave-company-api'
import { ActionDialog } from '@/components/ui/action-dialog'
import { loadHome } from './page-load'

/**
 * AC-33.19: any member leaves the open company. It is a lazy chunk, loaded on the first click. On success the page loads
 * afresh at home (another company opens, or the no-company page shows), so nothing cached of this company remains. The dialog
 * stays busy until the page is replaced. A 409 `last_owner` (AC-33.17) shows in the alert at the top.
 */
export default function LeaveCompanyDialog({ company, onClose }: Readonly<{ company: string; onClose: () => void }>) {
  return (
    <ActionDialog
      title={`Leave ${company}?`}
      description="You will no longer be able to open it. Your account and other companies are unchanged."
      confirmLabel="Leave company"
      busyLabel="Leaving…"
      tone="danger"
      action={leaveCompany}
      onClose={onClose}
      onDone={loadHome}
    />
  )
}
