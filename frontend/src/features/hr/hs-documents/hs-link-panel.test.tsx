import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'
import { sensitiveReply } from '@/test/sensitive'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

const linkPath = `/api/admin/employees/${detailId}/hs-link`
const url = 'https://app.example.com/hs/abc123'

afterEach(() => {
  vi.restoreAllMocks()
  Reflect.deleteProperty(navigator, 'clipboard')
})

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

/** Email link, then its confirmation (AC-47.23). */
async function sendByEmail(section: Awaited<ReturnType<typeof open>>['section']) {
  fireEvent.click(section.getByRole('button', { name: 'Email link' }))
  const dialog = within(await screen.findByRole('dialog', { name: 'Email a new link' }))
  fireEvent.click(dialog.getByRole('button', { name: 'Email link' }))
  return dialog
}

async function open(link: () => Reply, email: () => Reply = () => ({ status: 202, body: { jobId: 'j-1' } })) {
  const calls: string[] = []
  mockApi((method, requestUrl, body) => {
    const sensitive = sensitiveReply(method, requestUrl, body)
    if (sensitive) return sensitive
    if (method === 'POST') calls.push(requestUrl.pathname)
    if (requestUrl.pathname === linkPath) return link()
    if (requestUrl.pathname === `${linkPath}/email`) return email()
    return { status: 200, body: /\/(hs-acknowledgements|contracts)$/.test(requestUrl.pathname) ? [] : employeeDetailOf() }
  })
  renderApp(`/app/employees/${detailId}`)
  return { section: within(await screen.findByRole('region', { name: 'H&S documents' })), calls }
}

const issued = () => ({ status: 200, body: { url, expiresAt: '2026-12-13T00:00:00Z' } })

describe('AC-05.11 copy a new link', () => {
  it('asks for confirmation first, and cancelling issues nothing', async () => {
    const { section, calls } = await open(issued)

    fireEvent.click(section.getByRole('button', { name: 'Copy new link' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Copy a new link' }))
    expect(dialog.getByText(/The previous link stops working, also one that was sent by email. A link email that is still waiting to be sent is cancelled./)).toBeTruthy()
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(calls).toEqual([])
  })

  it('shows the read-only link with its expiry after confirming, and copies it', async () => {
    const writeText = vi.fn(() => Promise.resolve())
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })
    const { section, calls } = await open(issued)

    fireEvent.click(section.getByRole('button', { name: 'Copy new link' }))
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Create new link' }))

    const field = await section.findByLabelText<HTMLInputElement>('H&S link')
    expect(field.value).toBe(url)
    expect(field.readOnly).toBe(true)
    expect(section.getByText(/Expires 13 Dec 2026, 1:00 pm/)).toBeTruthy()
    expect(calls).toEqual([linkPath])
    fireEvent.click(section.getByRole('button', { name: 'Copy' }))
    expect(await section.findByRole('button', { name: 'Copied' })).toBeTruthy()
    expect(writeText).toHaveBeenCalledWith(url)
  })

  it('asks for a manual copy when the clipboard is refused', async () => {
    Object.defineProperty(navigator, 'clipboard', { value: { writeText: () => Promise.reject(new Error('no')) }, configurable: true })
    const { section } = await open(issued)
    fireEvent.click(section.getByRole('button', { name: 'Copy new link' }))
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Create new link' }))

    fireEvent.click(await section.findByRole('button', { name: 'Copy' }))

    expect((await section.findByRole('alert')).textContent).toContain('copy it manually')
  })

  it('shows the server message in the dialog for 409 employee_not_eligible and keeps it open', async () => {
    const { section } = await open(() => ({ status: 409, body: { errors: { status: ['The employee is not eligible.'] } } }))
    fireEvent.click(section.getByRole('button', { name: 'Copy new link' }))
    const dialog = within(await screen.findByRole('dialog'))
    fireEvent.click(dialog.getByRole('button', { name: 'Create new link' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('The employee is not eligible.')
    expect(section.queryByLabelText('H&S link')).toBeNull()
  })
})

describe('AC-05.11 email the link', () => {
  it('AC-47.23 asks for confirmation with its own warning, and cancelling sends nothing', async () => {
    const { section, calls } = await open(issued)

    fireEvent.click(section.getByRole('button', { name: 'Email link' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Email a new link' }))
    expect(dialog.getByText(/This happens when the email is sent. If a link email is already waiting, only that one is sent./)).toBeTruthy()
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(calls).toEqual([])
  })

  it('AC-47.2 queues the email and links to the Email log', async () => {
    const { section, calls } = await open(issued)

    await sendByEmail(section)

    expect(await section.findByText(/Link email queued/)).toBeTruthy()
    expect(section.getByRole('link', { name: 'Open the Email log' }).getAttribute('href')).toBe('/app/email-outbox')
    expect(calls).toEqual([`${linkPath}/email`])
  })

  it('shows the server message for 409 and a generic one for other failures', async () => {
    let reply: Reply = { status: 409, body: { errors: { status: ['The employee is not eligible.'] } } }
    const { section } = await open(issued, () => reply)

    const dialog = await sendByEmail(section)
    expect((await dialog.findByRole('alert')).textContent).toBe('The employee is not eligible.')

    reply = { status: 500, body: { title: 'x' } }
    fireEvent.click(dialog.getByRole('button', { name: 'Email link' }))
    await waitFor(() => expect(dialog.getByRole('alert').textContent).toBe('The action failed. Please try again.'))
    expect(screen.queryByText(/Link email queued/)).toBeNull()
  })
})

describe('AC-05.11 panel state', () => {
  it('drops the shown link when the email is queued, because the email will replace it', async () => {
    const { section } = await open(issued)
    fireEvent.click(section.getByRole('button', { name: 'Copy new link' }))
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Create new link' }))
    await section.findByLabelText('H&S link')

    await sendByEmail(section)

    expect(await section.findByText(/Link email queued/)).toBeTruthy()
    expect(section.queryByLabelText('H&S link')).toBeNull()
  })

  it('clears the dialog error when the dialog is closed and reopened', async () => {
    const { section } = await open(() => ({ status: 409, body: { errors: { status: ['The employee is not eligible.'] } } }))
    fireEvent.click(section.getByRole('button', { name: 'Copy new link' }))
    const first = within(await screen.findByRole('dialog'))
    fireEvent.click(first.getByRole('button', { name: 'Create new link' }))
    await first.findByRole('alert')
    fireEvent.click(first.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())

    fireEvent.click(section.getByRole('button', { name: 'Copy new link' }))

    const second = within(await screen.findByRole('dialog'))
    expect(second.queryByRole('alert')).toBeNull()
    expect(second.getByText(/A link email that is still waiting to be sent is cancelled/)).toBeTruthy()
  })
})

describe('AC-31.15 the panel follows hs.manage', () => {
  it('renders nothing for a Member, so the card has no empty gap', async () => {
    signInAs('Member')
    const { section } = await open(issued)

    expect(section.queryByRole('button', { name: 'Copy new link' })).toBeNull()
    expect(section.queryByRole('button', { name: 'Email link' })).toBeNull()
    // No empty wrapper is left in the card content.
    expect(screen.getByRole('region', { name: 'H&S documents' }).querySelectorAll('div:empty')).toHaveLength(0)
  })

  it('AC-31.21 keeps the refusal on screen after the buttons are withdrawn', async () => {
    const refusal = { status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } }
    const { section } = await open(issued, () => refusal)
    signInAs('Member')

    const dialog = await sendByEmail(section)

    expect((await dialog.findByRole('alert')).textContent).toBe('You do not have permission to do this.')
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Copy new link', hidden: true })).toBeNull())
    expect(dialog.getByRole('alert').textContent).toBe('You do not have permission to do this.')
  })
})
