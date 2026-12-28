import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { completeAdminOnboarding, emptyAdminOnboarding } from '@/test/onboarding'
import { renderApp } from '@/test/render-app'
import { shows } from '@/test/sensitive'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const group = (name: string) => within(screen.getByRole('region', { name }))

async function open(over: Parameters<typeof detailOf>[0] = {}) {
  serveDetail(detailOf(over))
  renderApp(`/app/candidates/${detailId}`)
  await screen.findByRole('heading', { name: 'Onboarding details' })
}

describe('onboarding details on the candidate page', () => {
  it('AC-10.16 AC-41.1 shows every submitted field grouped like the wizard, the hidden ones as the server masked them', async () => {
    await open({ onboarding: completeAdminOnboarding })

    const identity = group('Identity')
    for (const text of ['Augusta', 'Ada', 'Lovelace', '021 555 0100', 'Charles Babbage', 'Friend', '021 555 0199']) {
      expect(identity.getByText(text)).toBeTruthy()
    }
    expect(group('Right to work').getByText('Work visa')).toBeTruthy()
    const tax = group('Tax and bank')
    expect(tax.getByText('••• ••• 850')).toBeTruthy()
    expect(tax.getAllByText('•••')).toHaveLength(2)
    expect(tax.queryByText('M SL')).toBeNull()
  })

  it('AC-41.2 shows date of birth and address in full after Show, asks the server each time, and drops them on Hide', async () => {
    await open({ onboarding: completeAdminOnboarding })

    const identity = group('Identity')
    expect(identity.getByText('•• ••• 1990')).toBeTruthy()
    expect(identity.getByText('•••, Auckland')).toBeTruthy()
    fireEvent.click(identity.getByRole('button', { name: 'Show identity details' }))
    expect(await identity.findByText('2 Apr 1990')).toBeTruthy()
    expect(identity.getByText('1 Queen Street, Auckland')).toBeTruthy()
    fireEvent.click(identity.getByRole('button', { name: 'Hide identity details' }))
    expect(identity.getByText('•• ••• 1990')).toBeTruthy()
    expect(identity.queryByText('2 Apr 1990')).toBeNull()
    fireEvent.click(identity.getByRole('button', { name: 'Show identity details' }))
    expect(await identity.findByText('2 Apr 1990')).toBeTruthy()
    expect(shows.calls).toEqual(['Identity', 'Identity'])
  })

  it('AC-41.2 shows a loading state while the values are asked for', async () => {
    await open({ onboarding: completeAdminOnboarding })
    const identity = group('Identity')
    fireEvent.click(identity.getByRole('button', { name: 'Show identity details' }))
    expect(identity.getByRole('status').textContent).toContain('Loading the details')
    await identity.findByText('2 Apr 1990')
    expect(identity.queryByRole('status')).toBeNull()
  })

  it('AC-41.6 keeps the card hidden and offers Try again when Show fails', async () => {
    await open({ onboarding: completeAdminOnboarding })
    shows.fail = true
    const identity = group('Identity')
    fireEvent.click(identity.getByRole('button', { name: 'Show identity details' }))
    expect((await identity.findByRole('alert')).textContent).toContain('The details could not be loaded.')
    expect(identity.getByText('•• ••• 1990')).toBeTruthy()
    shows.fail = false
    fireEvent.click(identity.getByRole('button', { name: 'Try again' }))
    expect(await identity.findByText('2 Apr 1990')).toBeTruthy()
    expect(identity.queryByRole('alert')).toBeNull()
  })

  it('AC-41.2 keeps the visa expiry year only and the Expired badge, and reveals the date with its own Show', async () => {
    await open({ onboarding: { ...completeAdminOnboarding, visaExpiryMasked: '•• ••• 2026', visaExpired: true } })

    const work = group('Right to work')
    expect(work.getByText('•• ••• 2026')).toBeTruthy()
    expect(work.getByText('Expired')).toBeTruthy()
    fireEvent.click(work.getByRole('button', { name: 'Show right to work details' }))
    expect(await work.findByText('30 Jun 2027')).toBeTruthy()
  })

  it('AC-41.3 hides the IRD number, tax code, KiwiSaver and bank account until Show on Tax and bank, and the other groups stay masked', async () => {
    await open({ onboarding: completeAdminOnboarding })

    const tax = group('Tax and bank')
    expect(tax.getByText('••-••••-•••••••-•00')).toBeTruthy()
    fireEvent.click(tax.getByRole('button', { name: 'Show tax and bank details' }))
    expect(await tax.findByText('049091850')).toBeTruthy()
    expect(tax.getByText('M SL')).toBeTruthy()
    expect(tax.getByText('Enrolled in KiwiSaver')).toBeTruthy()
    expect(tax.getByText('3.5 %')).toBeTruthy()
    expect(tax.getByText('12-3456-7890123-000')).toBeTruthy()
    expect(group('Identity').getByText('•• ••• 1990')).toBeTruthy()
    fireEvent.click(tax.getByRole('button', { name: 'Hide tax and bank details' }))
    expect(tax.getByText('••• ••• 850')).toBeTruthy()
    expect(tax.queryByText('M SL')).toBeNull()
  })

  it('AC-41.1 hides the health answers behind a status line that counts the follow-ups', async () => {
    await open({ onboarding: completeAdminOnboarding })

    const health = group('Health declarations')
    expect(health.getByText('Completed · 2 answers need follow-up')).toBeTruthy()
    expect(health.queryByText('Peanuts')).toBeNull()
    expect(health.queryByText('Needs follow-up')).toBeNull()
  })

  it('AC-41.1 the status line counts one follow-up in the singular', async () => {
    await open({ onboarding: { ...completeAdminOnboarding, healthFollowUpCount: 1 } })
    expect(group('Health declarations').getByText('Completed · 1 answer needs follow-up')).toBeTruthy()
  })

  it('AC-41.1 the status line reads Completed when nothing needs a follow-up', async () => {
    await open({ onboarding: { ...completeAdminOnboarding, healthFollowUpCount: 0 } })
    expect(group('Health declarations').getByText('Completed')).toBeTruthy()
  })

  it('AC-41.2 AC-10.16 Show on the health group flags the follow-ups with their details, and only those; Hide hides them again', async () => {
    await open({ onboarding: completeAdminOnboarding })

    const health = group('Health declarations')
    fireEvent.click(health.getByRole('button', { name: 'Show health declarations' }))
    await waitFor(() => expect(health.getAllByText('Needs follow-up')).toHaveLength(2))
    expect(health.getByText('Peanuts')).toBeTruthy()
    expect(health.getByText('Bad back')).toBeTruthy()
    const illness = health.getByText('Do you have a communicable illness or infectious disease?').parentElement!
    expect(within(illness).queryByText('Needs follow-up')).toBeNull()
    fireEvent.click(health.getByRole('button', { name: 'Hide health declarations' }))
    expect(health.queryByText('Peanuts')).toBeNull()
    expect(shows.calls).toEqual(['health-details'])
  })

  it('AC-10.16 does not flag a visa that is still valid', async () => {
    await open({ onboarding: completeAdminOnboarding })

    expect(group('Right to work').queryByText('Expired')).toBeNull()
  })

  it('AC-10.3 opens a candidate created before the wizard, with every new field not provided and nothing to show', async () => {
    await open({ phone: null, dateOfBirthMasked: null, payRateSet: null, onboarding: emptyAdminOnboarding })

    expect(group('Identity').getAllByText('Not provided')).toHaveLength(5)
    expect(group('Health declarations').getAllByText('Not provided')).toHaveLength(1)
    expect(group('Health declarations').queryByRole('button')).toBeNull()
    expect(group('Tax and bank').queryByRole('button')).toBeNull()
    expect(group('Tax and bank').queryByText('KiwiSaver rate')).toBeNull()
    expect(screen.getByText('Pay rate').nextElementSibling!.textContent).toBe('Not provided')
  })
})
