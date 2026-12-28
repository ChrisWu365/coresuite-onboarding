import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { formAt, portalSummary, servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const lockedGet = () => ({ status: 403, body: { title: 'x', reason: 'locked' } })

async function open(over: Partial<typeof portalSummary> = {}) {
  const calls = servePortal({ get: lockedGet, summary: () => ({ status: 200, body: { ...portalSummary, ...over } }) })
  renderApp(`/onboard/${token}`)
  await screen.findByRole('heading', { name: 'Your submitted details' })
  return calls
}

describe('the summary of a finished candidate', () => {
  it('AC-11.11 shows every answer grouped by wizard step, with the documents', async () => {
    const calls = await open()

    expect(calls.map((call) => call.path)).toEqual([`/api/public/candidates/${token}`, `/api/public/candidates/${token}/summary`])
    expect(within(screen.getByRole('region', { name: 'Your details' })).getByText('Augusta')).toBeTruthy()
    expect(within(screen.getByRole('region', { name: 'Right to work' })).getByText('Work visa')).toBeTruthy()
    const tax = within(screen.getByRole('region', { name: 'Tax and bank' }))
    expect(tax.getByText('M SL')).toBeTruthy()
    expect(tax.getByText('Enrolled in KiwiSaver')).toBeTruthy()
    expect(tax.getByText('3.5 %')).toBeTruthy()
    const documents = within(screen.getByRole('region', { name: 'Documents' }))
    expect(documents.getByText('visa.pdf')).toBeTruthy()
    expect(documents.getByText(/Right to work proof, uploaded 2 Dec 2026/)).toBeTruthy()
  })

  it('AC-11.12 masks the IRD number and the bank account', async () => {
    await open()

    const tax = within(screen.getByRole('region', { name: 'Tax and bank' }))
    expect(tax.getByText('•••••850')).toBeTruthy()
    expect(tax.getByText('••••0000')).toBeTruthy()
    expect(document.body.textContent).not.toContain('049091850')
  })

  it('AC-11.12 shows the health answers as Yes or No', async () => {
    await open()

    const health = within(screen.getByRole('region', { name: 'Health declarations' }))
    expect(health.getAllByText('Yes')).toHaveLength(2)
    expect(health.getAllByText('No')).toHaveLength(3)
  })

  it('AC-11.14 says Not provided for every null, without masks', async () => {
    await open({
      legalMiddleName: null,
      irdNumberLast3: null,
      bankAccountLast4: null,
      health: null,
      kiwiSaverStatus: null,
      kiwiSaverRate: null,
      taxCode: null,
      documents: [],
    })

    expect(within(screen.getByRole('region', { name: 'Tax and bank' })).getAllByText('Not provided')).toHaveLength(4)
    expect(within(screen.getByRole('region', { name: 'Health declarations' })).getAllByText('Not provided')).toHaveLength(5)
    expect(screen.queryByText(/•/)).toBeNull()
    expect(screen.getByText('No documents uploaded.')).toBeTruthy()
  })

  it('AC-11.11 AC-11.15 is read-only: no form control, no button, no link', async () => {
    await open()

    expect(document.querySelector('input, select, textarea, form')).toBeNull()
    expect(screen.queryByRole('button')).toBeNull()
    expect(screen.queryByRole('link')).toBeNull()
  })

  it.each([
    ['PendingReview', 'Submitted — HR is reviewing your details'],
    ['ReadyForActivation', 'Submitted — waiting for HR to finish your onboarding'],
    ['Active', 'Onboarding complete'],
  ] as const)('AC-13.16 words the %s status in plain language', async (status, text) => {
    await open({ status })

    expect(screen.getByRole('status').textContent).toBe(text)
  })
})

describe('when the summary is not available', () => {
  it('AC-11.10 falls back to the static submitted state when the summary says locked', async () => {
    servePortal({ get: lockedGet, summary: lockedGet })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: 'Your details have already been submitted' })).toBeTruthy()
    expect(screen.queryByRole('button')).toBeNull()
  })

  it.each([
    [403, 'closed', 'This application is closed'],
    [403, 'expired', 'Link expired for your security'],
    [404, undefined, 'This link is not valid'],
  ])('shows the matching state for the summary answering %s %s', async (status, reason, title) => {
    servePortal({ get: lockedGet, summary: () => ({ status, body: { title: 'x', reason } }) })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
  })

  it('shows a loading state, then an error with Retry that recovers', async () => {
    let healthy = false
    servePortal({ get: lockedGet, summary: () => (healthy ? { status: 200, body: portalSummary } : { status: 500 }) })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByText('We could not load your details. Please try again.')).toBeTruthy()
    healthy = true
    screen.getByRole('button', { name: 'Try again' }).click()

    expect(await screen.findByRole('heading', { name: 'Your submitted details' })).toBeTruthy()
  })

  it('re-reads the form on Retry after the summary says not finished, so a reopened wizard comes back', async () => {
    let reopened = false
    const calls = servePortal({
      get: () => (reopened ? { status: 200, body: formAt([]) } : lockedGet()),
      summary: () => ({ status: 409, body: { title: 'x', errors: { status: ['not_finished'] } } }),
    })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByText('We could not load your details. Please try again.')).toBeTruthy()
    reopened = true
    screen.getByRole('button', { name: 'Try again' }).click()

    expect(await screen.findByRole('heading', { name: 'Your details' })).toBeTruthy()
    expect(calls.filter((call) => call.path === `/api/public/candidates/${token}`)).toHaveLength(2)
  })
})

describe('the summary of a candidate who finished the induction', () => {
  const finished = { status: 'ReadyForActivation', hasSignedAgreement: true, hasSignedHsAcknowledgement: true } as const

  it('AC-16.13 says the onboarding is complete and offers both signed downloads', async () => {
    const saved: string[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })
    Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:pdf'), revokeObjectURL: vi.fn() })
    const calls = servePortal({ get: lockedGet, summary: () => ({ status: 200, body: { ...portalSummary, ...finished } }), ack: () => ({ status: 200, body: 'pdf' }) })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: 'Your onboarding is complete' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download signed agreement' })).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Download signed H&S acknowledgement' }))

    await waitFor(() => expect(saved).toEqual(['H&S acknowledgement (signed).pdf']))
    expect(calls.at(-1)!.path).toBe(`/api/public/candidates/${token}/hs-acknowledgement/signed`)
  })

  it('AC-16.13 shows a retryable message when the acknowledgement download fails', async () => {
    servePortal({ get: lockedGet, summary: () => ({ status: 200, body: { ...portalSummary, ...finished } }), ack: () => ({ status: 500 }) })
    renderApp(`/onboard/${token}`)

    fireEvent.click(await screen.findByRole('button', { name: 'Download signed H&S acknowledgement' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Could not download the signed H&S acknowledgement. Please try again.')
  })

  it('AC-16.13 offers no acknowledgement before the declaration is signed', async () => {
    await open({ status: 'Active', hasSignedAgreement: true })

    expect(screen.queryByRole('heading', { name: 'Your onboarding is complete' })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Download signed H&S acknowledgement' })).toBeNull()
  })
})
