import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { click, open } from '@/test/candidate-detail'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Email = 'Sent' | 'NotRequested' | 'Failed'
const reply = (email: Email, submissionUrl: string | null = 'https://example.test/onboard/again') => () => ({
  status: 200,
  body: { candidate: detailOf({ status: 'Invited' }), link: { submissionUrl, expiresAt: '2026-12-10T00:00:00Z', email } },
})

async function send(write: ReturnType<typeof reply> | (() => { status: number; body: unknown })) {
  const api = await open('PendingReview', write)
  click('Request changes')
  const dialog = within(await screen.findByRole('dialog', { name: 'Request changes' }))
  fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: 'Check the IRD number' } })
  fireEvent.click(dialog.getByRole('button', { name: 'Request changes' }))
  return { api, dialog }
}
const result = async () => within(await screen.findByRole('dialog', { name: 'Changes requested' }))

async function openDialog() {
  const api = await open('PendingReview', reply('Sent'))
  click('Request changes')
  return { api, dialog: within(await screen.findByRole('dialog', { name: 'Request changes' })) }
}
type Dialog = Pick<typeof screen, 'getByLabelText' | 'getByRole'>
function submit(dialog: Dialog, value: string) {
  fireEvent.change(dialog.getByLabelText('Reason'), { target: { value } })
  fireEvent.click(dialog.getByRole('button', { name: 'Request changes' }))
}

describe('request changes', () => {
  it.each([
    ['', 'Reason is required.'],
    ['   ', 'Reason is required.'],
    ['x'.repeat(1001), 'Reason must be at most 1000 characters.'],
  ])('AC-46.22 refuses the reason "%s" without a request', async (value, message) => {
    const { api, dialog } = await openDialog()

    submit(dialog, value)

    expect((await dialog.findByRole('alert')).textContent).toBe(message)
    expect(api.writes()).toHaveLength(0)
  })

  it.each([' Phone is missing ', 'x'.repeat(1000)])('AC-46.22 sends the reason as typed: "%s"', async (value) => {
    const { api, dialog } = await openDialog()

    submit(dialog, value)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toEqual({ reason: value })
  })

  it('AC-46.22 Cancel sends nothing', async () => {
    const { api, dialog } = await openDialog()

    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()).toHaveLength(0)
  })

  it('AC-46.23 says the reason is sent by email', async () => {
    await open('PendingReview')
    click('Request changes')

    const dialog = within(await screen.findByRole('dialog'))
    expect(dialog.getByText(/gets this reason by email with a new link/)).toBeTruthy()
    expect(dialog.getByText(/it is sent by email/)).toBeTruthy()
  })

  it('AC-46.22 AC-46.24 posts the reason and shows that the email was sent, with the link', async () => {
    const { api } = await send(reply('Sent'))

    const shown = await result()
    expect(shown.getByText('Email sent')).toBeTruthy()
    expect(shown.getByText('The link was sent to ada@example.com.')).toBeTruthy()
    expect(shown.getByLabelText<HTMLInputElement>('Submission link').value).toBe('https://example.test/onboard/again')
    expect(api.writes()[0]!.path).toBe(`/api/admin/candidates/${detailId}/request-changes`)
    expect(api.writes()[0]!.body).toEqual({ reason: 'Check the IRD number' })

    fireEvent.click(shown.getByRole('button', { name: 'Done' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  it('AC-46.24 a failed email is an error that says to copy the link', async () => {
    await send(reply('Failed'))

    const shown = await result()
    const alert = shown.getByRole('alert')
    expect(alert.textContent).toContain('The email could not be sent')
    expect(alert.textContent).toContain('The change is saved. Copy the link and give it to the candidate yourself.')
  })

  it('AC-46.24 a member who gets no link is told to ask a colleague when the email failed', async () => {
    signInAs('Admin', permissionsOf.Admin.filter((permission) => permission !== 'pay.read'))
    await send(reply('Failed', null))

    const shown = await result()
    expect(shown.getByRole('alert').textContent).toContain('the old link no longer works. Ask a colleague with full access to make a new link.')
    expect(shown.queryByLabelText('Submission link')).toBeNull()
  })

  it('AC-46.2 shows the server message under the reason', async () => {
    const { dialog } = await send(() => ({ status: 400, body: { title: 'Bad', errors: { reason: ['Server says no.'] } } }))

    expect(await dialog.findByText('Server says no.')).toBeTruthy()
    expect(dialog.getByLabelText('Reason').getAttribute('aria-invalid')).toBe('true')
  })

  it('AC-46.32 on a 409 closes the dialog and shows the message', async () => {
    await send(() => ({ status: 409, body: { title: 'Conflict', errors: { status: ['The candidate is not pending review.'] } } }))

    expect((await screen.findByRole('alert')).textContent).toBe('The candidate is not pending review.')
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('AC-46.22 an invited candidate shows the reason HR gave', async () => {
    serveDetail(detailOf({ status: 'Invited', reviewNote: 'Fix the name' }))
    renderApp(`/app/candidates/${detailId}`)

    expect(await screen.findByText('Reason: Fix the name')).toBeTruthy()
    expect(screen.getByText('Changes requested')).toBeTruthy()
  })
})
