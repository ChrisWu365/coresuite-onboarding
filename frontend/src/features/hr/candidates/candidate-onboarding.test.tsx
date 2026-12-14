import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { completeOnboarding, emptyOnboarding } from '@/test/onboarding'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const group = (name: string) => within(screen.getByRole('region', { name }))

async function open(over: Parameters<typeof detailOf>[0] = {}) {
  serveDetail(detailOf(over))
  renderApp(`/candidates/${detailId}`)
  await screen.findByRole('heading', { name: 'Onboarding details' })
}

describe('onboarding details on the candidate page', () => {
  it('AC-10.16 AC-28.1 shows every submitted field grouped like the wizard, with the L1 values as they are', async () => {
    await open({ onboarding: completeOnboarding })

    const identity = group('Identity')
    for (const text of ['Augusta', 'Ada', 'Lovelace', '021 555 0100', 'Charles Babbage', 'Friend', '021 555 0199']) {
      expect(identity.getByText(text)).toBeTruthy()
    }
    expect(group('Right to work').getByText('Work visa')).toBeTruthy()
    const tax = group('Tax and bank')
    expect(tax.getByText('M SL')).toBeTruthy()
    expect(tax.getByText('Enrolled in KiwiSaver')).toBeTruthy()
    expect(tax.getByText('3.5 %')).toBeTruthy()
    expect(screen.getByText('$22.50 per hour')).toBeTruthy()
  })

  it('AC-28.2 masks date of birth and address, and shows them in full after Show and masked again after Hide (AC-28.5)', async () => {
    await open({ onboarding: completeOnboarding })

    const identity = group('Identity')
    expect(identity.getByText('•• ••• 1990')).toBeTruthy()
    expect(identity.getByText('•••, Auckland')).toBeTruthy()
    expect(identity.queryByText('1 Queen Street, Auckland')).toBeNull()
    fireEvent.click(identity.getByRole('button', { name: 'Show identity details' }))
    expect(identity.getByText('2 Apr 1990')).toBeTruthy()
    expect(identity.getByText('1 Queen Street, Auckland')).toBeTruthy()
    fireEvent.click(identity.getByRole('button', { name: 'Hide identity details' }))
    expect(identity.getByText('•• ••• 1990')).toBeTruthy()
    expect(identity.queryByText('2 Apr 1990')).toBeNull()
  })

  it('AC-28.2 masks the visa expiry date to its year, keeps the Expired badge, and reveals it with its own Show', async () => {
    await open({ onboarding: { ...completeOnboarding, visaExpiryDate: '2026-01-01', visaExpired: true } })

    const work = group('Right to work')
    expect(work.getByText('•• ••• 2026')).toBeTruthy()
    expect(work.getByText('Expired')).toBeTruthy()
    fireEvent.click(work.getByRole('button', { name: 'Show right to work details' }))
    expect(work.getByText('1 Jan 2026')).toBeTruthy()
  })

  it('AC-28.2 masks the IRD number and bank account until Show on Tax and bank, and the other groups stay masked (AC-28.5)', async () => {
    await open({ onboarding: completeOnboarding })

    const tax = group('Tax and bank')
    expect(tax.getByText('••••••850')).toBeTruthy()
    expect(tax.getByText('••-••••-••••••3-000')).toBeTruthy()
    expect(tax.queryByText('049091850')).toBeNull()
    fireEvent.click(tax.getByRole('button', { name: 'Show tax and bank details' }))
    expect(tax.getByText('049091850')).toBeTruthy()
    expect(tax.getByText('12-3456-7890123-000')).toBeTruthy()
    expect(group('Identity').getByText('•• ••• 1990')).toBeTruthy()
    fireEvent.click(tax.getByRole('button', { name: 'Hide tax and bank details' }))
    expect(tax.getByText('••••••850')).toBeTruthy()
  })

  it('AC-28.3 hides the health answers behind a status line that counts the follow-ups', async () => {
    await open({ onboarding: completeOnboarding })

    const health = group('Health declarations')
    expect(health.getByText('Completed · 2 answers need follow-up')).toBeTruthy()
    expect(health.queryByText('Peanuts')).toBeNull()
    expect(health.queryByText('Needs follow-up')).toBeNull()
  })

  it('AC-28.3 the status line counts one follow-up in the singular', async () => {
    await open({ onboarding: { ...completeOnboarding, health: { ...completeOnboarding.health!, manualLifting: { yes: false, details: null, needsFollowUp: false } } } })
    expect(group('Health declarations').getByText('Completed · 1 answer needs follow-up')).toBeTruthy()
  })

  it('AC-28.3 the status line reads Completed when nothing needs a follow-up', async () => {
    const health = completeOnboarding.health!
    await open({ onboarding: { ...completeOnboarding, health: { ...health, allergies: { yes: false, details: null, needsFollowUp: false }, manualLifting: { yes: false, details: null, needsFollowUp: false } } } })
    expect(group('Health declarations').getByText('Completed')).toBeTruthy()
  })

  it('AC-28.5 AC-10.16 Show on the health group flags the follow-ups with their details, and only those; Hide hides them again', async () => {
    await open({ onboarding: completeOnboarding })

    const health = group('Health declarations')
    fireEvent.click(health.getByRole('button', { name: 'Show health declarations' }))
    expect(health.getAllByText('Needs follow-up')).toHaveLength(2)
    expect(health.getByText('Peanuts')).toBeTruthy()
    expect(health.getByText('Bad back')).toBeTruthy()
    const illness = health.getByText('Do you have a communicable illness or infectious disease?').parentElement!
    expect(within(illness).queryByText('Needs follow-up')).toBeNull()
    fireEvent.click(health.getByRole('button', { name: 'Hide health declarations' }))
    expect(health.queryByText('Peanuts')).toBeNull()
  })

  it('AC-10.16 highlights an expired visa', async () => {
    await open({ onboarding: { ...completeOnboarding, visaExpiryDate: '2026-01-01', visaExpired: true } })

    expect(group('Right to work').getByText('Expired')).toBeTruthy()
  })

  it('AC-10.16 does not flag a visa that is still valid', async () => {
    await open({ onboarding: completeOnboarding })

    expect(group('Right to work').queryByText('Expired')).toBeNull()
  })

  it('AC-10.3 opens a candidate created before the wizard, with every new field not provided', async () => {
    await open({ payRate: null, phone: null, dateOfBirth: null, onboarding: emptyOnboarding })

    expect(group('Identity').getAllByText('Not provided')).toHaveLength(5)
    // AC-28.4: nothing to reveal, so no Show button; the health group reads Not provided.
    expect(group('Health declarations').getAllByText('Not provided')).toHaveLength(1)
    expect(group('Health declarations').queryByRole('button')).toBeNull()
    expect(group('Tax and bank').queryByRole('button')).toBeNull()
    expect(group('Tax and bank').queryByText('KiwiSaver rate')).toBeNull()
    expect(screen.getByText('Pay rate').nextElementSibling!.textContent).toBe('Not provided')
  })
})
