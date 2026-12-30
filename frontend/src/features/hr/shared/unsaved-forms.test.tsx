import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailOf } from '@/test/candidates'
import { employeeDetailOf } from '@/test/employees'
import { harbour, members } from '@/test/platform'
import { mockApi } from '@/test/render-app'
import { discard, keepEditing, noQuestion, question, renderGuarded } from '@/test/unsaved'
import { AssignSiteDialog } from '../assignments/assign-site-dialog'
import { EndAssignmentDialog } from '../assignments/end-assignment-dialog'
import { CandidateFormSheet } from '../candidates/candidate-form-sheet'
import { CloseCandidateDialog } from '../candidates/close-candidate-dialog'
import { CloseSignedDialog } from '../candidates/close-signed-dialog'
import { CorrectDetailsSheet } from '../candidates/correct-details-sheet'
import { RequestChangesDialog } from '../candidates/request-changes-dialog'
import { UploadTemplateSheet } from '../contract-templates/upload-template-sheet'
import { contractOf } from '../contracts/contract-fixtures'
import { SendContractDialog } from '../contracts/send-contract-dialog'
import { UploadContractDialog } from '../contracts/upload-contract-dialog'
import { ChangeLastDayDialog } from '../employees/change-last-day-dialog'
import { EmployeeFormSheet } from '../employees/employee-form-sheet'
import { StartOffboardingDialog } from '../employees/start-offboarding-dialog'
import { HsDocumentSheet } from '../hs-documents/hs-document-sheet'
import { InviteDialog } from '../members/invite-dialog'
import { ExpiryDialog } from '../platform/expiry-dialog'
import { NewCompanySheet } from '../platform/new-company-sheet'
import { RenameDialog } from '../platform/rename-dialog'
import { ReplacementDialog } from '../platform/replacement-dialog'
import { ReplyToDialog } from '../platform/reply-to-dialog'
import { ResetTwoFactorDialog } from '../platform/reset-two-factor-dialog'
import { StatusDialog } from '../platform/status-dialog'
import { SiteFormSheet } from '../sites/site-form-sheet'
import { emptyBody } from '@/test/paged'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockApi((_method, url) => ({ status: 200, body: emptyBody(url.pathname) }))
})

const none = () => {}
const dialogProps = (onClose: () => void) => ({ company: harbour, onClose, onDone: none, onStale: none })
const candidate = detailOf({ status: 'PendingReview' })
const employee = employeeDetailOf({ withheld: ['Personal'], offboardingDate: '2027-01-15' })

/** Every form of the design that takes typed input: what renders it, and one field to change. */
const forms: [name: string, render: (onClose: () => void) => ReactNode, field: string, value: string, cancel?: string][] = [
  ['close candidate', (close) => <CloseCandidateDialog candidate={candidate} onConflict={none} onClose={close} />, 'Reason', 'No show', 'Keep open'],
  ['close signed candidate', (close) => <CloseSignedDialog candidate={detailOf({ status: 'ContractSigned' })} onConflict={none} onClose={close} />, 'The candidate withdrew', 'click', 'Keep open'],
  ['request changes', (close) => <RequestChangesDialog candidate={candidate} onConflict={none} onClose={close} />, 'Reason', 'Fix the address'],
  ['new candidate', (close) => <CandidateFormSheet open onClose={close} />, 'Preferred name', 'Ada'],
  ['correct details', (close) => <CorrectDetailsSheet candidate={candidate} onConflict={none} onClose={close} />, 'Preferred name', 'Ada K'],
  ['edit employee', (close) => <EmployeeFormSheet employee={employee} open onClose={close} />, 'Full name', 'Noor K'],
  ['change last day', (close) => <ChangeLastDayDialog employee={employee} onDone={none} onConflict={none} onClose={close} />, 'Last day', '2027-02-01'],
  ['start offboarding', (close) => <StartOffboardingDialog employeeId="e-1" onDone={none} onConflict={none} onClose={close} />, 'Last day', '2027-02-01'],
  ['assign site', (close) => <AssignSiteDialog employeeId="e-1" choices={{ options: [], isPending: false, isError: false, onRetry: none }} onClose={close} />, 'Start date', '2027-02-01'],
  ['end assignment', (close) => <EndAssignmentDialog assignment={{ id: 'a', employeeId: 'e-1', startDate: '2026-01-01' }} siteId="s" onClose={close} />, 'End date', '2027-02-01'],
  ['send contract', (close) => <SendContractDialog contract={contractOf()} onClose={close} />, 'Sign by (optional)', '2027-02-01'],
  ['upload contract', (close) => <UploadContractDialog employeeId="e-1" onClose={close} />, 'Title', 'Agreement'],
  ['upload template', (close) => <UploadTemplateSheet onClose={close} />, 'Title', 'Agreement'],
  ['upload H&S document', (close) => <HsDocumentSheet mode="upload" onClose={close} />, 'Title', 'Manual handling'],
  ['invite member', (close) => <InviteDialog roles={[]} sites={[]} callerIsOwner onClose={close} onDone={none} />, 'Email', 'sam@example.com'],
  ['new site', (close) => <SiteFormSheet open site={undefined} onClose={close} />, 'Name', 'Penrose'],
  ['new company', (close) => <NewCompanySheet onClose={close} />, 'Name', 'Totara'],
  ['rename company', (close) => <RenameDialog {...dialogProps(close)} />, 'Name', 'Harbour 2'],
  ['change company last day', (close) => <ExpiryDialog {...dialogProps(close)} />, 'No end date', 'click'],
  ['replacement owner', (close) => <ReplacementDialog company={harbour} onClose={close} onDone={none} onMailFailed={none} onStale={none} />, 'Email', 'dana@example.com'],
  ['reply-to address', (close) => <ReplyToDialog {...dialogProps(close)} />, 'Reply-to address (optional)', 'hr@example.com'],
  ['reset two-factor', (close) => <ResetTwoFactorDialog companyId="t" member={members[0]!} onClose={close} onDone={none} />, 'Reason', 'Lost phone'],
  ['company status', (close) => <StatusDialog {...dialogProps(close)} />, 'Note (optional)', 'Late payment'],
]

async function open(render: (onClose: () => void) => ReactNode, field: string) {
  const onClose = vi.fn()
  renderGuarded(render(onClose))
  const dialog = await screen.findByRole('dialog')
  const input = await within(dialog).findByLabelText<HTMLInputElement>(field)
  return { onClose, dialog, input }
}

const change = (input: HTMLInputElement, value: string) =>
  value === 'click' ? fireEvent.click(input) : fireEvent.change(input, { target: { value } })

describe('every form asks before changed input is lost', () => {
  it.each(forms)('AC-48.14 %s: Escape and Cancel ask, Keep editing keeps the value, Discard closes', async (_name, render, field, value, cancel = 'Cancel') => {
    const { onClose, dialog, input } = await open(render, field)
    change(input, value)
    const entered = [input.value, input.checked]

    fireEvent.keyDown(input, { key: 'Escape' })
    await keepEditing()
    await waitFor(() => expect(noQuestion()).toBe(true))
    expect([input.value, input.checked]).toEqual(entered)
    fireEvent.click(within(dialog).getByRole('button', { name: cancel }))
    await question()
    expect(onClose).not.toHaveBeenCalled()
    await discard()

    expect(onClose).toHaveBeenCalledOnce()
  })

  it.each(forms)('AC-48.15 %s: an unchanged form closes at once', async (_name, render, field, _value, cancel = 'Cancel') => {
    const { onClose, dialog } = await open(render, field)

    fireEvent.click(within(dialog).getByRole('button', { name: cancel }))

    expect(onClose).toHaveBeenCalledOnce()
    expect(noQuestion()).toBe(true)
  })

  it('AC-48.14 asks on the X of a sheet, and a status choice alone counts and can be changed back', async () => {
    const { onClose, dialog } = await open((close) => <StatusDialog {...dialogProps(close)} />, 'Note (optional)')
    const choices = within(dialog).getAllByRole('radio')
    fireEvent.click(choices[1]!)
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    await keepEditing()
    fireEvent.click(choices[0]!)
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    expect(onClose).toHaveBeenCalledOnce()
  })

  it('AC-48.16 a site sheet cannot be closed while it saves', async () => {
    vi.mocked(fetch).mockImplementation(() => new Promise(() => {}))
    const { onClose, dialog, input } = await open((close) => <SiteFormSheet open site={undefined} onClose={close} />, 'Name')
    change(input, 'Penrose')

    fireEvent.click(within(dialog).getByRole('button', { name: 'Create site' }))
    await waitFor(() => expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(true))
    fireEvent.click(within(dialog).getByRole('button', { name: 'Close' }))

    expect(noQuestion()).toBe(true)
    expect(onClose).not.toHaveBeenCalled()
  })
})
