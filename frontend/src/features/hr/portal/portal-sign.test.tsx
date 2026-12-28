import { fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { portalAgreement, portalSummary, servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'
import { consentText } from './sign-form'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
  const ctx = { fillRect: vi.fn(), beginPath: vi.fn(), moveTo: vi.fn(), lineTo: vi.fn(), stroke: vi.fn() }
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(ctx as unknown as CanvasRenderingContext2D)
  vi.spyOn(HTMLCanvasElement.prototype, 'toDataURL').mockReturnValue('data:image/png;base64,QUJD')
  Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:pdf'), revokeObjectURL: vi.fn() })
})

const lockedGet = () => ({ status: 403, body: { title: 'x', reason: 'locked' } })
const ready = { status: 200, body: { ...portalSummary, status: 'ContractReady' } }
const signButton = () => screen.getByRole<HTMLButtonElement>('button', { name: 'Sign Agreement' })
const consent = () => screen.getByLabelText<HTMLInputElement>(consentText)
const base = { get: lockedGet, summary: () => ready, agreement: () => ({ status: 200, body: portalAgreement }), pdf: () => ({ status: 200, body: 'pdf' }), induction: () => ({ status: 200, body: { items: [], allCompleted: true } }) }

async function open(sign?: Parameters<typeof servePortal>[0]['sign'], extra: Parameters<typeof servePortal>[0] = {}) {
  const calls = servePortal({ ...base, sign, ...extra })
  renderApp(`/onboard/${token}`)
  await screen.findByRole('heading', { name: 'Your employment agreement' })
  return calls
}

function draw() {
  const pad = screen.getByLabelText('Signature drawing area')
  fireEvent.pointerDown(pad, { clientX: 1, clientY: 1, pointerId: 1 })
  fireEvent.pointerMove(pad, { clientX: 30, clientY: 20, pointerId: 1 })
  fireEvent.pointerUp(pad, { clientX: 30, clientY: 20, pointerId: 1 })
}

describe('step 2, signing', () => {
  it('AC-14.1 starts with consent unchecked and Sign Agreement disabled', async () => {
    await open()

    expect(consent().checked).toBe(false)
    expect(signButton().disabled).toBe(true)
    expect(await screen.findByLabelText('Agreement page 1 of 1')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download unsigned draft' })).toBeTruthy()
  })

  it('AC-14.1 enables signing only with consent and a signature', async () => {
    await open()

    fireEvent.click(consent())
    expect(signButton().disabled).toBe(true)
    draw()
    expect(signButton().disabled).toBe(false)
    fireEvent.click(consent())
    expect(signButton().disabled).toBe(true)
    fireEvent.click(consent())
    fireEvent.click(screen.getByRole('button', { name: 'Clear' }))
    expect(signButton().disabled).toBe(true)
  })

  it('AC-14.2 sends the drawn signature as raw base64 and continues at step 3 with the signed page', async () => {
    const calls = await open(() => ({ status: 200, body: { signedAt: '2026-12-08T01:00:00Z', emailSent: true } }))
    fireEvent.click(consent())
    draw()

    fireEvent.click(signButton())

    expect(await screen.findByRole('heading', { name: 'Your agreement is signed' })).toBeTruthy()
    expect(calls.find((call) => call.path.endsWith('/agreement/sign'))!.body).toEqual({ consent: true, drawnSignaturePng: 'QUJD', typedSignature: null })
    expect(screen.queryByRole('note')).toBeNull()
    expect(screen.getByRole('button', { name: 'Download signed agreement' })).toBeTruthy()
  })

  it('AC-14.2 sends the typed name, trimmed, with no image', async () => {
    const calls = await open(() => ({ status: 200, body: { signedAt: '2026-12-08T01:00:00Z', emailSent: true } }))
    fireEvent.click(consent())
    fireEvent.click(screen.getByRole('tab', { name: 'Type' }))
    expect(screen.getByText(/must match the legal name you entered in step 1/)).toBeTruthy()
    expect(signButton().disabled).toBe(true)
    fireEvent.change(screen.getByLabelText('Full legal name'), { target: { value: '  Augusta Lovelace ' } })

    fireEvent.click(signButton())

    await screen.findByRole('heading', { name: 'Your agreement is signed' })
    expect(calls.find((call) => call.path.endsWith('/agreement/sign'))!.body).toEqual({ consent: true, drawnSignaturePng: null, typedSignature: 'Augusta Lovelace' })
  })

  it('AC-14.5 shows the server field errors and keeps the form', async () => {
    await open(() => ({ status: 400, body: { title: 'x', errors: { typedSignature: ['The typed name must match your legal name.'] } } }))
    fireEvent.click(consent())
    fireEvent.click(screen.getByRole('tab', { name: 'Type' }))
    fireEvent.change(screen.getByLabelText('Full legal name'), { target: { value: 'Someone' } })

    fireEvent.click(signButton())

    expect((await screen.findByRole('alert')).textContent).toBe('The typed name must match your legal name.')
    expect(signButton().disabled).toBe(false)
  })

  it('AC-14.6 explains a 403 no_agreement', async () => {
    await open(() => ({ status: 403, body: { title: 'x', reason: 'no_agreement' } }))
    fireEvent.click(consent())
    draw()

    fireEvent.click(signButton())

    expect((await screen.findByRole('alert')).textContent).toContain('can no longer be signed')
  })

  it('AC-14.6 swaps in the expired page on a 403 expired', async () => {
    await open(() => ({ status: 403, body: { title: 'x', reason: 'expired' } }))
    fireEvent.click(consent())
    draw()

    fireEvent.click(signButton())

    expect(await screen.findByRole('heading', { name: 'Link expired for your security' })).toBeTruthy()
  })

  it('AC-14.7 says nothing was saved on a server error, and signing can be retried', async () => {
    await open(() => ({ status: 500 }))
    fireEvent.click(consent())
    draw()

    fireEvent.click(signButton())

    expect((await screen.findByRole('alert')).textContent).toContain('nothing was saved')
    await waitFor(() => expect(signButton().disabled).toBe(false))
  })

  it('AC-14.8 shows the not-emailed notice and downloads the signed copy', async () => {
    const saved: string[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })
    const calls = await open(() => ({ status: 200, body: { signedAt: '2026-12-08T01:00:00Z', emailSent: false } }), { signed: () => ({ status: 200, body: 'pdf' }) })
    fireEvent.click(consent())
    draw()
    fireEvent.click(signButton())

    expect((await screen.findByRole('note')).textContent).toContain('could not email')
    fireEvent.click(screen.getByRole('button', { name: 'Download signed agreement' }))

    await waitFor(() => expect(saved).toEqual(['Employment agreement (signed).pdf']))
    expect(calls.at(-1)!.path).toBe(`/api/public/candidates/${token}/agreement/signed`)
  })

  it('AC-14.9 shows a retryable message when the signed download fails', async () => {
    await open(() => ({ status: 200, body: { signedAt: '2026-12-08T01:00:00Z', emailSent: true } }), { signed: () => ({ status: 500 }) })
    fireEvent.click(consent())
    draw()
    fireEvent.click(signButton())
    fireEvent.click(await screen.findByRole('button', { name: 'Download signed agreement' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Could not download the signed agreement. Please try again.')
  })
})

describe('the summary of a signed candidate', () => {
  it('AC-14.9 offers the signed download when hasSignedAgreement is true', async () => {
    servePortal({ get: lockedGet, summary: () => ({ status: 200, body: { ...portalSummary, status: 'Active', hasSignedAgreement: true } }) })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: 'Your agreement is signed' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download signed agreement' })).toBeTruthy()
  })

  it('AC-11.15 offers no download while the agreement is not signed', async () => {
    servePortal({ get: lockedGet, summary: () => ({ status: 200, body: portalSummary }) })
    renderApp(`/onboard/${token}`)
    await screen.findByRole('heading', { name: 'Your submitted details' })

    expect(screen.queryByRole('button', { name: 'Download signed agreement' })).toBeNull()
  })
})
