import { screen, within } from '@testing-library/react'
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
  it('AC-10.16 shows every submitted field grouped like the wizard, with IRD and bank account in full', async () => {
    await open({ onboarding: completeOnboarding })

    const identity = group('Identity')
    for (const text of ['Augusta', 'Ada', 'Lovelace', '2 Apr 1990', '1 Queen Street, Auckland', '021 555 0100', 'Charles Babbage', 'Friend', '021 555 0199']) {
      expect(identity.getByText(text)).toBeTruthy()
    }
    const work = group('Right to work')
    expect(work.getByText('Work visa')).toBeTruthy()
    expect(work.getByText('30 Jun 2027')).toBeTruthy()
    const tax = group('Tax and bank')
    expect(tax.getByText('049091850')).toBeTruthy()
    expect(tax.getByText('M SL')).toBeTruthy()
    expect(tax.getByText('Enrolled in KiwiSaver')).toBeTruthy()
    expect(tax.getByText('3.5 %')).toBeTruthy()
    expect(tax.getByText('12-3456-7890123-000')).toBeTruthy()
    expect(screen.getByText('$22.50 per hour')).toBeTruthy()
  })

  it('AC-10.16 flags the health answers that need a follow-up, with their details, and only those', async () => {
    await open({ onboarding: completeOnboarding })

    const health = group('Health declarations')
    expect(health.getAllByText('Needs follow-up')).toHaveLength(2)
    expect(health.getByText('Peanuts')).toBeTruthy()
    expect(health.getByText('Bad back')).toBeTruthy()
    const illness = health.getByText('Do you have a communicable illness or infectious disease?').parentElement!
    expect(within(illness).queryByText('Needs follow-up')).toBeNull()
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
    expect(group('Health declarations').getAllByText('Not provided')).toHaveLength(5)
    expect(group('Tax and bank').queryByText('KiwiSaver rate')).toBeNull()
    expect(screen.getByText('Pay rate').nextElementSibling!.textContent).toBe('Not provided')
  })
})
