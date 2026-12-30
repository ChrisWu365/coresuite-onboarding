import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailOf } from '@/test/candidates'
import { chooseInBrowser } from '@/test/choose-file'
import { TenantContext } from '@/components/layout/tenant-context'
import { adminUser, mockApi } from '@/test/render-app'
import { sensitiveReply } from '@/test/sensitive'
import { discard, keepEditing, noQuestion, question, renderGuarded } from '@/test/unsaved'
import { ApproveDialog } from '../candidates/approve-dialog'
import { RegenerateLinkDialog } from '../candidates/regenerate-link-dialog'
import { UploadTemplateSheet } from '../contract-templates/upload-template-sheet'
import { contractOf } from '../contracts/contract-fixtures'
import { SignContractDialog } from '../contracts/sign-contract-dialog'
import { UploadContractDialog } from '../contracts/upload-contract-dialog'
import { AssignHsDocumentDialog } from '../hs-documents/assign-hs-document-dialog'
import { HsDocumentSheet } from '../hs-documents/hs-document-sheet'
import { ChangeRoleDialog } from '../members/change-role-dialog'
import { DocumentUploadForm } from './document-upload-form'
import { documentTypes } from './document-types'
import { emptyBody } from '@/test/paged'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockApi((method, url, body) => sensitiveReply(method, url, body) ?? { status: 200, body: emptyBody(url.pathname) })
})

const none = () => {}

async function open(render: (onClose: () => void) => ReactNode) {
  const onClose = vi.fn()
  renderGuarded(render(onClose))
  const dialog = within(await screen.findByRole('dialog'))
  const cancel = () => fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))
  return { onClose, dialog, cancel }
}

const pdf = () => new File(['%PDF'], 'signed.pdf', { type: 'application/pdf' })

const fileForms: [string, (onClose: () => void) => ReactNode, string][] = [
  ['sign contract', (close) => <SignContractDialog contract={contractOf()} onClose={close} />, 'Signed PDF file'],
  ['upload contract', (close) => <UploadContractDialog employeeId="e-1" onClose={close} />, 'PDF file'],
  ['upload template', (close) => <UploadTemplateSheet onClose={close} />, 'Word file (.docx)'],
  ['H&S document', (close) => <HsDocumentSheet mode="upload" onClose={close} />, 'File (PDF or Word)'],
]

const quiz = [1, 2, 3].map((n) => ({ text: `Q${n}`, options: ['a', 'b'], correctOptionIndex: 0 }))

describe('forms with files, quizzes and state of their own', () => {
  it.each(fileForms)('AC-48.15 %s: a chosen file asks, and removing it does not', async (_name, render, label) => {
    const { onClose, dialog, cancel } = await open(render)
    chooseInBrowser(dialog.getByLabelText(label), pdf())
    cancel()
    await keepEditing()
    expect(dialog.getByText('signed.pdf')).toBeTruthy()

    fireEvent.click(dialog.getByRole('button', { name: 'Remove' }))
    await waitFor(() => expect(dialog.queryByText('signed.pdf')).toBeNull())
    cancel()

    expect(onClose).toHaveBeenCalledOnce()
    expect(noQuestion()).toBe(true)
  })

  it('AC-48.15 compares quiz questions by content: a copied quiz is unchanged until edited', async () => {
    const { onClose, dialog, cancel } = await open((close) => (
      <HsDocumentSheet mode="publish" hsDocumentId="h" nextVersion={2} isMandatory currentQuiz={quiz} onClose={close} />
    ))
    const text = dialog.getByLabelText('Question 1 text')
    fireEvent.change(text, { target: { value: 'Q1!' } })
    cancel()
    await keepEditing()
    fireEvent.change(text, { target: { value: 'Q1' } })
    cancel()

    expect(onClose).toHaveBeenCalledOnce()
  })

  it('AC-48.15 counts the "Add quiz" switch, and switching it back off does not ask', async () => {
    const { onClose, dialog, cancel } = await open((close) => (
      <HsDocumentSheet mode="publish" hsDocumentId="h" nextVersion={2} isMandatory={false} currentQuiz={null} onClose={close} />
    ))
    const toggle = dialog.getByRole('switch', { name: 'Add quiz' })
    fireEvent.click(toggle)
    cancel()
    await keepEditing()
    fireEvent.click(toggle)
    cancel()

    expect(onClose).toHaveBeenCalledOnce()
  })

  it('AC-48.14 approve: a typed start date asks', async () => {
    const { onClose, dialog, cancel } = await open((close) => (
      <ApproveDialog candidate={detailOf({ startDate: null })} result={undefined} pending={false} error={undefined} onConfirm={none} onClose={close} />
    ))
    fireEvent.change(dialog.getByLabelText('Start date'), { target: { value: '2027-02-01' } })
    cancel()
    await discard()

    expect(onClose).toHaveBeenCalledOnce()
  })

  it('AC-48.14 assign H&S document: the choice asks, and back to the start does not', async () => {
    const { onClose, dialog, cancel } = await open((close) => <AssignHsDocumentDialog hsDocumentId="h" title="Manual handling" onClose={close} />)
    fireEvent.click(dialog.getByLabelText('All eligible employees'))
    cancel()
    await keepEditing()
    fireEvent.click(dialog.getByLabelText('Selected employees'))
    cancel()

    expect(onClose).toHaveBeenCalledOnce()
  })

  it('AC-48.16 never asks for one selection (change role)', async () => {
    const roles = [{ id: 'r1', name: 'Owner', isOwner: true }, { id: 'r2', name: 'Member', isOwner: false }]
    const member = { userId: 'u', email: 'a@b.nz', roleId: 'r1', role: 'Owner', isOwner: true, isYou: false, since: '2026-01-01T00:00:00Z' }
    const first = await open((close) => <ChangeRoleDialog member={member as never} roles={roles as never} sites={[]} callerIsOwner onClose={close} onDone={none} />)
    fireEvent.change(first.dialog.getByRole('combobox'), { target: { value: 'r2' } })
    first.cancel()

    expect(first.onClose).toHaveBeenCalledOnce()
    expect(noQuestion()).toBe(true)
  })

  it('AC-48.16 the regenerate link dialog closes at once with its one tick box unticked', async () => {
    const company = adminUser.tenants[0]!
    const { onClose, dialog, cancel } = await open((close) => (
      // The box shows only to a caller who may see the link, so the dialog needs a company with its permissions.
      <TenantContext value={{ tenants: [company], active: company }}>
        <RegenerateLinkDialog link={undefined} pending={false} error={undefined} onConfirm={none} onClose={close} />
      </TenantContext>
    ))
    fireEvent.click(dialog.getByRole('checkbox', { name: 'Send the link by email' }))
    expect(dialog.getByRole<HTMLInputElement>('checkbox').checked).toBe(false)
    cancel()

    expect(onClose).toHaveBeenCalledOnce()
    expect(noQuestion()).toBe(true)
  })

  it.each([
    ['asks on an admin page', true],
    ['never asks in the portal', false],
  ])('AC-48.18 the document upload %s', async (_name, askOnLeave) => {
    const types = documentTypes
    renderGuarded(<DocumentUploadForm askOnLeave={askOnLeave} types={types} upload={() => Promise.resolve()} />)
    fireEvent.change(await screen.findByLabelText('PDF file'), { target: { files: [pdf()] } })

    fireEvent.click(screen.getByRole('link', { name: 'Leave the page' }))

    if (askOnLeave) await question()
    else expect(await screen.findByRole('heading', { name: 'Other page' })).toBeTruthy()
    expect(noQuestion()).toBe(!askOnLeave)
  })
})
