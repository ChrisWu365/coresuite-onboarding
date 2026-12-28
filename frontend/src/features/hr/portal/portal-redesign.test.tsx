import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { emptyOnboarding } from '@/test/onboarding'
import { completeForm, portalAgreement, portalForm, portalSummary, serveWizard, servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
  const ctx = { fillRect: vi.fn(), beginPath: vi.fn(), moveTo: vi.fn(), lineTo: vi.fn(), stroke: vi.fn() }
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(ctx as unknown as CanvasRenderingContext2D)
  Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:pdf'), revokeObjectURL: vi.fn() })
})

const lockedGet = () => ({ status: 403, body: { title: 'x', reason: 'locked' } })

describe('AC-25.1 the portal frame around a real page', () => {
  it('shows the product header and one main column, and no admin shell, on /apply', async () => {
    servePortal({ get: () => ({ status: 200, body: portalForm }) })
    renderApp(`/onboard/${token}`)

    await screen.findByRole('heading', { name: 'Complete your details' })

    const header = screen.getByRole('banner')
    expect(within(header).getByText('CoreSuite')).toBeTruthy()
    expect(within(header).getByText('Secure link')).toBeTruthy()
    expect(screen.getAllByRole('main')).toHaveLength(1)
    expect(screen.queryByRole('navigation', { name: 'Main' })).toBeNull()
    expect(screen.queryByRole('button', { name: /sign in/i })).toBeNull()
  })
})

describe('AC-25.3 the intro card and the step indicator', () => {
  it('AC-25.3 shows the labelled rows, five bars with the current one marked, and the progress footer', async () => {
    serveWizard({ ...portalForm, completedSteps: ['Identity'] })
    renderApp(`/onboard/${token}`)

    await screen.findByText('Step 2 of 5: Right to work')

    expect(screen.getByText('Preferred name')).toBeTruthy()
    expect(screen.getByText('Job role')).toBeTruthy()
    const bars = within(screen.getByRole('navigation', { name: 'Progress' })).getAllByRole('listitem')
    expect(bars).toHaveLength(5)
    expect(bars[0]!.className).toContain('bg-success')
    expect(bars[1]!.className).toContain('bg-accent')
    expect(bars[1]!.getAttribute('aria-current')).toBe('step')
    expect(bars[2]!.className).toContain('bg-border')
    expect(screen.getByText('Your progress is saved at every step.')).toBeTruthy()
  })

  it('AC-25.3 shows HR\'s change request as a warning alert that keeps role="note"', async () => {
    servePortal({ get: () => ({ status: 200, body: { ...portalForm, reviewNote: 'Please check the address' } }) })
    renderApp(`/onboard/${token}`)

    const note = await screen.findByRole('note')

    expect(note.textContent).toContain('HR asked for changes:')
    expect(note.textContent).toContain('Please check the address')
    expect(note.className).toContain('bg-warning-soft')
  })
})

describe('AC-25.4 the step card', () => {
  it('AC-25.4 puts Next above Back in full-width 48 px buttons and groups the emergency contact', async () => {
    serveWizard({ ...portalForm, completedSteps: ['Identity'] })
    renderApp(`/onboard/${token}`)
    await screen.findByText('Right to work in New Zealand')
    fireEvent.click(screen.getByRole('button', { name: 'Back' }))
    await screen.findByLabelText('Legal first name')

    const nextButton = screen.getByRole('button', { name: 'Next' })
    expect(nextButton.className).toContain('h-12')
    expect(nextButton.className).toContain('w-full')
    expect(screen.queryByRole('button', { name: 'Back' })).toBeNull()
    expect(screen.getByRole('heading', { name: 'Emergency contact' })).toBeTruthy()
  })

  it('AC-25.4 lists Next before Back on a later step', async () => {
    serveWizard({ ...portalForm, completedSteps: ['Identity'] })
    renderApp(`/onboard/${token}`)
    await screen.findByText('Right to work in New Zealand')

    const labels = screen.getAllByRole('button').map((button) => button.textContent)
    expect(labels.indexOf('Next')).toBeLessThan(labels.indexOf('Back'))
  })
})

describe('AC-25.5 the proof of right to work', () => {
  it('uses the shared file field and shows an uploaded proof with a tick in the success colour', async () => {
    serveWizard({ ...completeForm, onboarding: emptyOnboarding, completedSteps: ['Identity'] })
    renderApp(`/onboard/${token}`)
    await screen.findByText('Right to work in New Zealand')

    const input = screen.getByLabelText<HTMLInputElement>('Proof of right to work')
    expect(input.type).toBe('file')
    expect(screen.getByText(/PDF, JPEG or PNG, up to 10 MB/)).toBeTruthy()
    const uploaded = screen.getByText(/Choose another file to replace it/).closest('p')!
    expect(uploaded.textContent).toBe('Uploaded: visa.pdf. Choose another file to replace it.')
    expect(uploaded.className).toContain('text-success')
  })
})

describe('AC-25.6 the health tiles', () => {
  it('shows Yes and No as two 44 px tiles side by side in a bordered group per question', async () => {
    serveWizard({ ...completeForm, onboarding: emptyOnboarding, completedSteps: ['Identity', 'RightToWork', 'TaxAndBank'] })
    renderApp(`/onboard/${token}`)
    await screen.findByText('Health declarations')

    const group = screen.getByRole('group', { name: 'Do you have any allergies?' })
    expect(group.className).toContain('border')
    const yes = within(group).getByLabelText('Yes')
    const no = within(group).getByLabelText('No')
    expect(yes.closest('label')!.className).toContain('min-h-11')
    expect(yes.closest('label')!.parentElement).toBe(no.closest('label')!.parentElement)
    expect(yes.closest('label')!.parentElement!.className).toContain('grid-cols-2')
    fireEvent.click(within(group).getByText('Yes'))
    expect((yes as HTMLInputElement).checked).toBe(true)
  })
})

describe('AC-25.8 the agreement page', () => {
  const base = { get: lockedGet, summary: () => ({ status: 200, body: { ...portalSummary, status: 'ContractReady' } }), agreement: () => ({ status: 200, body: portalAgreement }), pdf: () => ({ status: 200, body: 'pdf' }) }

  it('AC-25.8 has two cards, label / value rows, a Draw / Type segmented control and a full-width Sign button', async () => {
    servePortal(base)
    renderApp(`/onboard/${token}`)
    await screen.findByRole('heading', { name: 'Your employment agreement' })

    expect(screen.getByRole('heading', { name: 'Sign the agreement' })).toBeTruthy()
    expect(screen.getAllByRole('term').map((term) => term.textContent)).toEqual(['Agreement', 'Job role', 'Pay rate', 'Start date', 'Generated'])
    expect(screen.getByText('$28.50 per hour')).toBeTruthy()
    const tabs = screen.getAllByRole('tab')
    expect(tabs.map((tab) => tab.textContent)).toEqual(['Draw', 'Type'])
    expect(tabs[0]!.getAttribute('aria-selected')).toBe('true')
    expect(screen.getByText('Sign with your finger or mouse')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Clear' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Sign Agreement' }).className).toContain('h-12')

    fireEvent.click(tabs[1]!)
    expect(screen.getByLabelText('Full legal name')).toBeTruthy()
    expect(screen.queryByText('Sign with your finger or mouse')).toBeNull()
    expect(screen.getByRole('tab', { name: 'Type' }).getAttribute('aria-selected')).toBe('true')
  })

  it('AC-25.15 operates Draw / Type as a tab list: roving tab stop, arrow keys, a labelled panel', async () => {
    servePortal(base)
    renderApp(`/onboard/${token}`)
    await screen.findByRole('heading', { name: 'Sign the agreement' })

    const draw = screen.getByRole('tab', { name: 'Draw' })
    const type = screen.getByRole('tab', { name: 'Type' })
    expect([draw.tabIndex, type.tabIndex]).toEqual([0, -1])
    expect(screen.getByRole('tabpanel').getAttribute('aria-labelledby')).toBe(draw.id)
    expect(draw.getAttribute('aria-controls')).toBe(screen.getByRole('tabpanel').id)

    fireEvent.keyDown(draw, { key: 'ArrowRight' })
    expect(type.getAttribute('aria-selected')).toBe('true')
    expect(document.activeElement).toBe(type)
    expect([draw.tabIndex, type.tabIndex]).toEqual([-1, 0])
    expect(screen.getByRole('tabpanel').getAttribute('aria-labelledby')).toBe(type.id)

    fireEvent.keyDown(type, { key: 'ArrowLeft' })
    expect(draw.getAttribute('aria-selected')).toBe('true')
    expect(document.activeElement).toBe(draw)
    fireEvent.keyDown(draw, { key: 'End' })
    expect(type.getAttribute('aria-selected')).toBe('true')
    fireEvent.keyDown(type, { key: 'Home' })
    expect(draw.getAttribute('aria-selected')).toBe('true')
  })
})

describe('AC-25.11 link states', () => {
  it.each([
    [403, 'expired', 'warning'],
    [404, undefined, 'danger'],
    [403, 'closed', 'neutral'],
  ])('shows a %s %s link as one card with a %s icon', async (status, reason, tone) => {
    servePortal({ get: () => ({ status, body: { title: 'x', reason } }) })
    renderApp(`/onboard/${token}`)

    await screen.findByRole('heading', { level: 1 })

    expect(document.body.querySelector(`[data-tone="${tone}"]`)).toBeTruthy()
  })

  it('shows the finished candidate\'s submitted state with a success icon', async () => {
    serveWizard(completeForm, { submit: () => ({ status: 200, body: { status: 'PendingReview', submittedAt: '2026-12-03T01:00:00Z' } }) })
    renderApp(`/onboard/${token}`)
    await screen.findByText('Review your details')

    fireEvent.click(screen.getByRole('button', { name: 'Submit my details' }))

    await screen.findByRole('heading', { name: 'Thank you, your details have been submitted' })
    expect(document.body.querySelector('[data-tone="success"]')).toBeTruthy()
  })
})

describe('AC-25.12 the finished candidate\'s summary', () => {
  it('shows a header card, one card per group with label / value rows and no form control', async () => {
    servePortal({ get: lockedGet, summary: () => ({ status: 200, body: portalSummary }) })
    renderApp(`/onboard/${token}`)

    await screen.findByRole('heading', { name: 'Your submitted details' })

    expect(screen.getByRole('status').textContent).toBe('Submitted — HR is reviewing your details')
    const tax = within(screen.getByRole('region', { name: 'Tax and bank' }))
    expect(tax.getByText('•••••850')).toBeTruthy()
    expect(tax.getByText('IRD number').tagName).toBe('DT')
    expect(screen.queryByRole('textbox')).toBeNull()
    expect(screen.queryByRole('button')).toBeNull()
    expect(screen.getByText('These details are read-only. Contact HR if something needs to change.')).toBeTruthy()
  })

  it('shows the signed-agreement banner with its download', async () => {
    servePortal({ get: lockedGet, summary: () => ({ status: 200, body: { ...portalSummary, status: 'ReadyForActivation', hasSignedAgreement: true } }) })
    renderApp(`/onboard/${token}`)

    const banner = await screen.findByRole('region', { name: 'Your agreement is signed' })

    expect(within(banner).getByRole('button', { name: 'Download signed agreement' })).toBeTruthy()
  })
})
