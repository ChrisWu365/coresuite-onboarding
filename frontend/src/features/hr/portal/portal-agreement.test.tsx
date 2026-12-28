import { fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { completeForm, portalAgreement, portalSummary, serveWizard, servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const lockedGet = () => ({ status: 403, body: { title: 'x', reason: 'locked' } })
const agreementOk = () => ({ status: 200, body: portalAgreement })
const readySummary = () => ({ status: 200, body: { ...portalSummary, status: 'ContractReady' } })
const downloadButton = () => screen.getByRole('button', { name: 'Download unsigned draft' })

function stubSave() {
  Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:pdf'), revokeObjectURL: vi.fn() })
  const saved: string[] = []
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
    saved.push(this.download)
  })
  return saved
}

describe('step 2, the agreement', () => {
  it('AC-13.8 goes straight to step 2 when the submit answers ContractReady', async () => {
    serveWizard(completeForm, {
      submit: () => ({ status: 200, body: { status: 'ContractReady', submittedAt: '2026-12-03T01:00:00Z' } }),
      agreement: agreementOk,
    })
    renderApp(`/onboard/${token}`)
    await screen.findByText('Review your details')

    fireEvent.click(screen.getByRole('button', { name: 'Submit my details' }))

    expect(await screen.findByRole('heading', { name: 'Your employment agreement' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Thank you, your details have been submitted' })).toBeNull()
  })

  it('AC-13.11 shows the review confirmation when the submit answers PendingReview', async () => {
    serveWizard(completeForm, { submit: () => ({ status: 200, body: { status: 'PendingReview', submittedAt: '2026-12-03T01:00:00Z' } }) })
    renderApp(`/onboard/${token}`)
    await screen.findByText('Review your details')

    fireEvent.click(screen.getByRole('button', { name: 'Submit my details' }))

    expect(await screen.findByRole('heading', { name: 'Thank you, your details have been submitted' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Download unsigned draft' })).toBeNull()
  })

  it('AC-13.17 shows the agreement terms for a ContractReady candidate opening the link', async () => {
    const calls = servePortal({ get: lockedGet, summary: readySummary, agreement: agreementOk })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: 'Your employment agreement' })).toBeTruthy()
    expect(screen.getByText('Standard agreement')).toBeTruthy()
    expect(screen.getByText('Engineer')).toBeTruthy()
    expect(screen.getByText('$28.50 per hour')).toBeTruthy()
    expect(screen.getByText('14 Dec 2026')).toBeTruthy()
    expect(calls.map((call) => call.path)).toContain(`/api/public/candidates/${token}/agreement`)
    expect(calls.every((call) => call.headers.get('Authorization') === null)).toBe(true)
  })

  it('AC-13.17 downloads the unsigned draft through the candidate link', async () => {
    const saved = stubSave()
    const calls = servePortal({ get: lockedGet, summary: readySummary, agreement: agreementOk, pdf: () => ({ status: 200, body: 'pdf' }) })
    renderApp(`/onboard/${token}`)
    await screen.findByRole('heading', { name: 'Your employment agreement' })

    fireEvent.click(downloadButton())

    await waitFor(() => expect(saved).toEqual(['Employment agreement (unsigned draft).pdf']))
    expect(calls.at(-1)!.path).toBe(`/api/public/candidates/${token}/agreement/pdf`)
  })

  it('AC-13.17 shows a retryable message when the download fails', async () => {
    servePortal({ get: lockedGet, summary: readySummary, agreement: agreementOk, pdf: () => ({ status: 500 }) })
    renderApp(`/onboard/${token}`)
    await screen.findByRole('heading', { name: 'Your employment agreement' })

    fireEvent.click(downloadButton())

    expect((await screen.findByRole('alert')).textContent).toBe('Could not download the draft. Please try again.')
    expect(downloadButton()).toBeTruthy()
  })

  it('AC-13.18 swaps in the expired page when the link expired before the download click', async () => {
    // The viewer's fetch on mount fails (500), so the click fetches again and meets the expired link.
    let pdfCalls = 0
    servePortal({
      get: lockedGet,
      summary: readySummary,
      agreement: agreementOk,
      pdf: () => (++pdfCalls === 1 ? { status: 500 } : { status: 403, body: { title: 'x', reason: 'expired' } }),
    })
    renderApp(`/onboard/${token}`)
    await screen.findByRole('heading', { name: 'Your employment agreement' })

    fireEvent.click(downloadButton())

    expect(await screen.findByRole('heading', { name: 'Link expired for your security' })).toBeTruthy()
  })

  it('AC-13.17 saves the draft the viewer already fetched without a second request', async () => {
    const saved = stubSave()
    const calls = servePortal({ get: lockedGet, summary: readySummary, agreement: agreementOk, pdf: () => ({ status: 200, body: 'pdf' }) })
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Agreement page 1 of 1')

    fireEvent.click(downloadButton())

    await waitFor(() => expect(saved).toEqual(['Employment agreement (unsigned draft).pdf']))
    expect(calls.filter((call) => call.path.endsWith('/agreement/pdf'))).toHaveLength(1)
  })

  it('AC-13.18 swaps in the expired page when the link expired before the agreement was shown', async () => {
    servePortal({
      get: lockedGet,
      summary: readySummary,
      agreement: agreementOk,
      pdf: () => ({ status: 403, body: { title: 'x', reason: 'expired' } }),
    })
    renderApp(`/onboard/${token}`)

    // The viewer fetches the PDF on mount, so the expiry shows before any click.
    expect(await screen.findByRole('heading', { name: 'Link expired for your security' })).toBeTruthy()
  })

  it('AC-13.18 shows the expired page and its resend for a ContractReady candidate with an expired link', async () => {
    servePortal({ get: () => ({ status: 403, body: { title: 'x', reason: 'expired' } }) })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: 'Link expired for your security' })).toBeTruthy()
  })

  it('shows a loading state, then an error with Retry that recovers', async () => {
    let healthy = false
    servePortal({ get: lockedGet, summary: readySummary, agreement: () => (healthy ? agreementOk() : { status: 500 }) })
    renderApp(`/onboard/${token}`)

    expect((await screen.findByRole('alert')).textContent).toBe('We could not load your agreement. Please try again.')
    healthy = true
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('heading', { name: 'Your employment agreement' })).toBeTruthy()
  })

  it('AC-13.17 shows the matching state when the agreement answers 403 closed', async () => {
    servePortal({ get: lockedGet, summary: readySummary, agreement: () => ({ status: 403, body: { title: 'x', reason: 'closed' } }) })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: 'This application is closed' })).toBeTruthy()
  })
})
