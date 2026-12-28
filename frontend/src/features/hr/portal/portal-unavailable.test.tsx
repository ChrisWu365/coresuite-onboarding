import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { fillIdentity, next, portalForm, portalSummary, servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const unavailable = () => ({ status: 403, body: { title: 'x', reason: 'unavailable' } })
const lockedGet = () => ({ status: 403, body: { title: 'x', reason: 'locked' } })
const title = 'This page is not available right now'

function expectNeutralPage() {
  expect(screen.getByRole('heading', { name: title })).toBeTruthy()
  expect(screen.getByText('Please contact your employer.')).toBeTruthy()
  expect(screen.queryByRole('button')).toBeNull()
  expect(document.body.textContent).not.toMatch(/suspend|payment|expired|billing/i)
}

describe('a company without access, seen from the candidate portal', () => {
  it('AC-29.26 shows the neutral page on the first load, with no retry and no word about why', async () => {
    const calls = servePortal({ get: unavailable })

    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expectNeutralPage()
    expect(calls).toHaveLength(1)
  })

  it('AC-29.26 shows it when "Send me a new link" is refused', async () => {
    servePortal({ get: () => ({ status: 403, body: { title: 'x', reason: 'expired' } }), resend: unavailable })
    renderApp(`/onboard/${token}`)

    fireEvent.click(await screen.findByRole('button', { name: 'Send me a new link' }))

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expectNeutralPage()
  })

  it('AC-37.7 replaces the open step when a save is refused', async () => {
    servePortal({ get: () => ({ status: 200, body: portalForm }), step: unavailable })
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Legal first name')
    fillIdentity()

    next()

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expectNeutralPage()
  })

  it('AC-37.7 shows it when the summary is refused after the form said locked', async () => {
    servePortal({ get: lockedGet, summary: unavailable })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expectNeutralPage()
  })

  it.each([
    ['signed agreement', 'Download signed agreement', { hasSignedAgreement: true, hasSignedHsAcknowledgement: false }],
    ['signed H&S acknowledgement', 'Download signed H&S acknowledgement', { hasSignedAgreement: true, hasSignedHsAcknowledgement: true }],
  ] as const)('AC-37.7 replaces the page when the %s download is refused', async (_name, button, flags) => {
    servePortal({
      get: lockedGet,
      summary: () => ({ status: 200, body: { ...portalSummary, status: 'ReadyForActivation', ...flags } }),
      signed: unavailable,
      ack: unavailable,
    })
    renderApp(`/onboard/${token}`)

    fireEvent.click(await screen.findByRole('button', { name: button }))

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expectNeutralPage()
  })
})
