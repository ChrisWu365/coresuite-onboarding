import { fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const expiredGet = () => ({ status: 403, body: { title: 'x', reason: 'expired' } })
const sendButton = () => screen.getByRole('button', { name: 'Send me a new link' })

async function open(resend: () => { status: number; body?: unknown } | Promise<{ status: number; body?: unknown }>) {
  const calls = servePortal({ get: expiredGet, resend })
  renderApp(`/onboard/${token}`)
  await screen.findByRole('heading', { name: 'Link expired for your security' })
  return calls
}

describe('the expired link state', () => {
  it('AC-11.1 offers a new link and shows none of the candidate details', async () => {
    await open(() => ({ status: 202 }))

    expect(sendButton().hasAttribute('disabled')).toBe(false)
    expect(screen.queryByText('Ada Lovelace')).toBeNull()
    expect(screen.queryByText(/@/)).toBeNull()
  })

  it('AC-11.2 disables the button while the request runs, then confirms without an address', async () => {
    let finish: (reply: { status: number }) => void = () => undefined
    const calls = await open(() => new Promise((resolve) => (finish = resolve)))

    fireEvent.click(sendButton())

    await waitFor(() => expect(sendButton().hasAttribute('disabled')).toBe(true))
    fireEvent.click(sendButton())
    expect(calls.filter((call) => call.path.endsWith('/resend-link'))).toHaveLength(1)
    finish({ status: 202 })
    const status = await screen.findByRole('status')
    expect(status.textContent).toBe('A new link has been sent to the email address we have on file.')
    expect(screen.queryByRole('button', { name: 'Send me a new link' })).toBeNull()
  })

  it('AC-11.7 shows the try-again message on 503 and keeps the button usable', async () => {
    const calls = await open(() => ({ status: 503, body: { title: 'x', detail: 'We could not send a new link. Please try again in a few minutes.' } }))

    fireEvent.click(sendButton())

    expect((await screen.findByRole('alert')).textContent).toBe('We could not send a new link. Please try again in a few minutes.')
    expect(sendButton().hasAttribute('disabled')).toBe(false)
    fireEvent.click(sendButton())
    await waitFor(() => expect(calls.filter((call) => call.path.endsWith('/resend-link'))).toHaveLength(2))
  })

  it('AC-11.7 does not say to try again when the mail service refuses', async () => {
    await open(() => ({ status: 503, body: { title: 'x', reason: 'email_failed', detail: 'x' } }))

    fireEvent.click(sendButton())

    expect((await screen.findByRole('alert')).textContent).toBe('We could not send a new link. Please contact the person who invited you.')
  })

  it('AC-11.7 says to try again tomorrow when the email limit of the day is used up', async () => {
    await open(() => ({ status: 503, body: { title: 'x', reason: 'email_daily_limit', detail: 'x' } }))

    fireEvent.click(sendButton())

    expect((await screen.findByRole('alert')).textContent).toBe('We could not send a new link today. Please try again tomorrow.')
  })

  it('shows the fixed too-many-attempts message on 429', async () => {
    await open(() => ({ status: 429 }))

    fireEvent.click(sendButton())

    expect((await screen.findByRole('alert')).textContent).toMatch(/too many/i)
  })

  it('says the link is still valid on 409', async () => {
    await open(() => ({ status: 409, body: { title: 'x', errors: { token: ['The current link has not expired yet.'] } } }))

    fireEvent.click(sendButton())

    expect((await screen.findByRole('alert')).textContent).toContain('still valid')
  })

  it.each([
    [404, undefined, 'This link is not valid'],
    [403, 'locked', 'Your details have already been submitted'],
    [403, 'closed', 'This application is closed'],
  ])('AC-11.6 moves to the matching state when the resend gets %s %s', async (status, reason, title) => {
    await open(() => ({ status, body: { title: 'x', reason } }))

    fireEvent.click(sendButton())

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Send me a new link' })).toBeNull()
  })
})
