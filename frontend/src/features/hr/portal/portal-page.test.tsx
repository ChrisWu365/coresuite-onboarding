import { fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken, signIn } from '@/auth/userManager'
import { isPublicPath } from '@/routes/__root'
import { completeForm, portalForm, servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  // A candidate has no session.
  vi.mocked(getAccessToken).mockResolvedValue(null)
  vi.mocked(signIn).mockReset()
})

const open = () => renderApp(`/apply/${token}`)

describe('public route', () => {
  it('matches only paths under /apply/', () => {
    expect(isPublicPath('/apply/abc')).toBe(true)
    expect(isPublicPath('/apply')).toBe(false)
    expect(isPublicPath('/applyX')).toBe(false)
    expect(isPublicPath('/apply-admin')).toBe(false)
    expect(isPublicPath('/sites')).toBe(false)
    expect(isPublicPath('/candidates/apply/x')).toBe(false)
  })

  it('renders without sign-in, without the admin shell and without any admin or authenticated request', async () => {
    const calls = servePortal({ get: () => ({ status: 200, body: portalForm }) })

    open()

    expect(await screen.findByRole('heading', { name: 'Complete your details' })).toBeTruthy()
    expect(signIn).not.toHaveBeenCalled()
    expect(getAccessToken).not.toHaveBeenCalled()
    expect(screen.queryByRole('complementary')).toBeNull()
    expect(screen.queryByRole('link', { name: 'Sites' })).toBeNull()
    expect(calls.map((call) => call.path)).toEqual([`/api/public/candidates/${token}`])
    expect(calls.every((call) => call.headers.get('Authorization') === null)).toBe(true)
  })

  it('does not call sign-in when the portal answers 401', async () => {
    servePortal({ get: () => ({ status: 401 }) })

    open()

    expect(await screen.findByText('Something went wrong')).toBeTruthy()
    expect(signIn).not.toHaveBeenCalled()
  })
})

describe('states', () => {
  it('shows a loading state first', async () => {
    servePortal({ get: () => ({ status: 200, body: portalForm }) })
    open()
    expect((await screen.findByRole('status')).textContent).toBe('Loading…')
    await screen.findByRole('heading', { name: 'Complete your details' })
  })

  it('shows the read-only name and position, the expiry and no review note on a fresh link', async () => {
    servePortal({ get: () => ({ status: 200, body: portalForm }) })

    open()

    expect(await screen.findByText('Ada Lovelace')).toBeTruthy()
    expect(screen.getByText('Engineer')).toBeTruthy()
    expect(screen.getByText(/This link expires 10 Dec 2026/)).toBeTruthy()
    expect(screen.queryByRole('note')).toBeNull()
    expect(screen.getByText('Preferred name')).toBeTruthy()
    expect(screen.getByText('Job role')).toBeTruthy()
    expect(screen.queryByLabelText('Full name')).toBeNull()
  })

  it('shows the review note prominently and prefills the saved identity answers', async () => {
    servePortal({
      get: () => ({
        status: 200,
        body: { ...completeForm, status: 'ChangesRequested', reviewNote: 'Please double-check the address', completedSteps: [] },
      }),
    })

    open()

    expect((await screen.findByRole('note')).textContent).toContain('Please double-check the address')
    expect(screen.getByLabelText<HTMLInputElement>('Legal first name').value).toBe('Augusta')
    expect(screen.getByLabelText<HTMLInputElement>('Date of birth').value).toBe('1990-04-02')
    expect(screen.getByLabelText<HTMLInputElement>('Mobile phone').value).toBe('021 555 0100')
    expect(screen.getByLabelText<HTMLInputElement>('Residential address').value).toBe('1 Queen Street')
    expect(screen.getByLabelText<HTMLInputElement>('Emergency contact name').value).toBe('Charles Babbage')
    expect(screen.getByLabelText<HTMLInputElement>('Emergency contact phone').value).toBe('021 555 0199')
    expect(screen.getByLabelText<HTMLInputElement>('Emergency contact relationship').value).toBe('Friend')
  })

  it('lists the candidate documents as metadata only, with no download, on the review step', async () => {
    servePortal({ get: () => ({ status: 200, body: completeForm }) })

    open()

    const row = await screen.findByRole('row', { name: /visa.pdf/ })
    expect(row.textContent).toContain('Right to work proof')
    expect(row.textContent).toContain('2.0 KB')
    expect(screen.queryByRole('button', { name: /Download/ })).toBeNull()
    expect(screen.queryByRole('link', { name: /visa/ })).toBeNull()
  })

  it.each([
    [404, undefined, 'This link is not valid'],
    [403, 'expired', 'Link expired for your security'],
    [403, 'locked', 'Your details have already been submitted'],
    [403, 'closed', 'This application is closed'],
  ])('AC-10.6 shows the message for %s %s', async (status, reason, title) => {
    // A locked form leads to the summary (AC-11.11); there the same 403 locked keeps the static state (AC-11.10).
    servePortal({ get: () => ({ status, body: { title: 'x', reason } }), summary: () => ({ status, body: { title: 'x', reason } }) })

    open()

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expect(screen.queryByLabelText('Mobile phone')).toBeNull()
  })

  it('shows a generic message with a retry for any other failure', async () => {
    let healthy = false
    servePortal({ get: () => (healthy ? { status: 200, body: portalForm } : { status: 500 }) })

    open()

    expect(await screen.findByRole('alert')).toBeTruthy()
    expect(screen.getByText('Something went wrong')).toBeTruthy()
    healthy = true
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByRole('heading', { name: 'Complete your details' })).toBeTruthy()
  })

  it('shows the generic message when the network fails', async () => {
    vi.mocked(fetch).mockRejectedValue(new TypeError('Failed to fetch'))

    open()

    await waitFor(() => expect(screen.getByText('Something went wrong')).toBeTruthy())
  })

  it('AC-02.38 shows the too-many-attempts message when the link lookup gets 429, and not the server detail', async () => {
    servePortal({ get: () => ({ status: 429, body: { title: 'Too Many Requests', detail: 'Rate limit exceeded for this client.' } }) })

    open()

    expect((await screen.findByRole('alert')).textContent).toBe('Too many attempts. Please wait a minute and try again.')
    expect(screen.queryByText(/Rate limit exceeded/)).toBeNull()
    expect(vi.mocked(fetch)).toHaveBeenCalledTimes(1)
  })
})
