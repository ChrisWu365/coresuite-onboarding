import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { company, dialogClosed, fieldProblem, harbour, leaving, openDialog, refusal, servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const path = 'POST /api/platform/tenants/t-harbour/deletion'
const cancelPath = 'POST /api/platform/tenants/t-summit/deletion/cancel'

async function open(writes = {}) {
  const server = servePlatform({ companies: [harbour], writes })
  renderApp('/platform/t-harbour')
  return { server, dialog: await openDialog('Delete company', 'Delete Harbour Crew?') }
}

type Dialog = Awaited<ReturnType<typeof openDialog>>

function submit(dialog: Dialog, { reason = 'ContractEnded', name = 'Harbour Crew', code = '123 456' } = {}) {
  fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: reason } })
  fireEvent.change(dialog.getByLabelText('Type the company name to confirm: Harbour Crew'), { target: { value: name } })
  fireEvent.change(dialog.getByLabelText('6-digit code of your authenticator app'), { target: { value: code } })
  fireEvent.click(dialog.getByRole('button', { name: 'Close and delete in 90 days' }))
}

describe('deleting a company', () => {
  it('AC-60.1 AC-60.4 AC-60.8 sends reason, name and code, then shows the day and hides the other changes', async () => {
    const { server, dialog } = await open()
    expect(dialog.getByText('t-harbour')).toBeTruthy()
    expect(dialog.getByText('3 Mar 2026')).toBeTruthy()
    submit(dialog)

    await dialogClosed()
    expect(server.writes()[0]!.body).toEqual({ reason: 'ContractEnded', companyName: 'Harbour Crew', code: '123456', version: 1 })
    expect(screen.getByText('The company is closed')).toBeTruthy()
    expect(screen.getByText('This company is deleted on 30 Mar 2027')).toBeTruthy()
    expect(screen.getByText(/Reason: the contract ended\. Asked for on 30 Dec 2026\./)).toBeTruthy()
    for (const name of ['Rename', 'Change status', 'Change last day', 'Delete company']) expect(screen.queryByRole('button', { name })).toBeNull()
    expect(screen.queryByRole('heading', { name: 'Owner' })).toBeNull()
    expect(screen.queryByRole('heading', { name: 'Email settings' })).toBeNull()
    expect(screen.getByRole('heading', { name: 'Members' })).toBeTruthy()
    expect(screen.queryByText('Expired')).toBeNull()
  })

  it('AC-60.1 asks for every field and sends nothing without them', async () => {
    const { server, dialog } = await open()
    submit(dialog, { reason: '', name: '', code: '12' })
    expect(await dialog.findByText('Choose a reason.')).toBeTruthy()
    expect(dialog.getByText('Type the name of the company.')).toBeTruthy()
    expect(dialog.getByText('Type the 6 digits your authenticator app shows.')).toBeTruthy()
    expect(server.writes()).toHaveLength(0)
  })

  it.each([
    ['companyName', 'This is not the name of the company.'],
    ['code', 'This code is wrong or was used already.'],
    ['reason', 'Choose one of the reasons.'],
  ])('AC-60.2 puts a 400 under %s on its field', async (field, message) => {
    const { dialog } = await open({ [path]: fieldProblem({ [field]: [message] }) })
    submit(dialog)
    expect(await dialog.findByText(message)).toBeTruthy()
  })

  it.each(['account_locked', 'first_company'])('AC-60.2 shows a 409 %s at the top of the dialog', async (reason) => {
    const { dialog } = await open({ [path]: refusal(409, reason, { status: [`Refused: ${reason}`] }) })
    submit(dialog)
    expect(await dialog.findByText(`Refused: ${reason}`)).toBeTruthy()
  })

  it.each(['tenant_stale', 'tenant_leaving'])('AC-60.2 AC-60.3 offers Reload after a 409 %s', async (reason) => {
    const { dialog } = await open({ [path]: refusal(409, reason) })
    submit(dialog)
    await dialogClosed()
    expect(screen.getByRole('button', { name: 'Reload' })).toBeTruthy()
  })

  it('AC-60.2 only says that the first company cannot be deleted', async () => {
    servePlatform({ companies: [company('t-first', 'First Crew', { canBeDeleted: false })] })
    renderApp('/platform/t-first')
    expect(await screen.findByText('The first company of this installation cannot be deleted.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Delete company' })).toBeNull()
  })
})

describe('cancelling a deletion', () => {
  async function cancel(writes = {}) {
    const server = servePlatform({ companies: [leaving()], writes })
    renderApp('/platform/t-summit')
    const dialog = await openDialog('Cancel the deletion', 'Cancel the deletion?')
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel the deletion' }))
    return { server, dialog }
  }

  it('AC-60.7 cancels with the loaded version and offers the other changes again', async () => {
    const { server } = await cancel()
    await dialogClosed()
    expect(server.writes()[0]!.body).toEqual({ version: 1 })
    expect(screen.getByText('Summit Staffing is open again, as it was before.')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Rename' })).toBeTruthy()
  })

  it.each([
    [404, 'This company was already deleted'],
    [503, 'The deletion could not be cancelled'],
  ])('AC-60.7 explains a %i and keeps the dialog', async (status, title) => {
    const { dialog } = await cancel({ [cancelPath]: { status, body: { title: 'No', status } } })
    expect(await dialog.findByText(title)).toBeTruthy()
  })

  it.each(['tenant_stale', 'not_leaving'])('AC-60.7 offers Reload after a 409 %s', async (reason) => {
    await cancel({ [cancelPath]: refusal(409, reason) })
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(screen.getByRole('button', { name: 'Reload' })).toBeTruthy()
  })

  it('AC-60.22 says that the deletion is on hold and names no day', async () => {
    servePlatform({ companies: [leaving({ onHold: true })] })
    renderApp('/platform/t-summit')
    const notice = await screen.findByRole('alert')
    expect(within(notice).getByText('The deletion of this company is on hold')).toBeTruthy()
    expect(screen.queryByText(/This company is deleted on/)).toBeNull()
    expect(screen.getByRole('button', { name: 'Cancel the deletion' })).toBeTruthy()
  })
})

describe('the change-status dialog', () => {
  it('AC-60.3 never offers Leaving', async () => {
    servePlatform({ companies: [company('t-harbour', 'Harbour Crew', { allowedStatuses: ['Leaving', 'Suspended'] })] })
    renderApp('/platform/t-harbour')
    const dialog = await openDialog('Change status', 'Change status of Harbour Crew')
    expect(dialog.getAllByRole('radio')).toHaveLength(1)
    expect(dialog.queryByRole('radio', { name: /Leaving/ })).toBeNull()
  })
})
