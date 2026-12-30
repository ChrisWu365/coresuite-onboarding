import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { PermissionKey } from '@/api/me-api'
import { getAccessToken } from '@/auth/userManager'
import { detailId as candidateId, detailOf, serveDetail } from '@/test/candidates'
import { detailId as employeeId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { completeAdminOnboarding, emptyAdminOnboarding } from '@/test/onboarding'
import { renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'
import type { WithheldGroup } from './shared/withheld'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const noAccess = 'You do not have access to these details'
const without = (...lacking: PermissionKey[]) => permissionsOf.Admin.filter((permission) => !lacking.includes(permission))
const region = (name: string) => within(screen.getByRole('region', { name }))
const showButton = (root: ReturnType<typeof region>, what: string) => root.queryByRole('button', { name: `Show ${what}` })

const signature = {
  signedAt: '2026-12-08T01:05:00Z',
  signedAtNz: '8 December 2026 14:05 NZDT',
  ipAddressMasked: '203.0.•••.•••',
  userAgentMasked: 'TestBrowser/1.0 •••',
  method: 'Typed' as const,
  typedName: 'Augusta Lovelace',
  unsignedSha256: 'a'.repeat(64),
  signedSha256: 'b'.repeat(64),
  signedDocumentId: 'doc-signed-1',
}

// What the server sends for each group the caller lacks: the values are null (never absent), and `withheld` names the group.
const withheldValues: Record<WithheldGroup, Parameters<typeof detailOf>[0]> = {
  Personal: {
    dateOfBirthMasked: null,
    addressMasked: null,
    onboarding: {
      ...completeAdminOnboarding,
      visaExpiryMasked: null,
      visaExpired: null,
      irdNumberMasked: null,
      taxCodeProvided: null,
      kiwiSaverProvided: null,
      bankAccountMasked: null,
    },
    signature: { ...signature, ipAddressMasked: null },
  },
  Health: { onboarding: { ...completeAdminOnboarding, healthProvided: null, healthFollowUpCount: null } },
  Pay: { payRateSet: null },
  // Only on the employee page, for a member limited to sites (slice 55).
  Records: {},
  Contact: {},
}
const candidateWith = (...groups: WithheldGroup[]) =>
  detailOf({ status: 'PendingReview', onboarding: completeAdminOnboarding, signature, ...groups.reduce((acc, group) => ({ ...acc, ...withheldValues[group] }), {}), withheld: groups })

async function openCandidate(detail: ReturnType<typeof detailOf>) {
  serveDetail(detail)
  renderApp(`/app/candidates/${candidateId}`)
  await screen.findByRole('heading', { name: 'Onboarding details' })
}

describe('AC-31.14 a candidate with full access looks and works as before', () => {
  it('shows masked values with their Show buttons, the pay rate, the follow-up alert and no no-access note', async () => {
    signInAs('Admin')
    await openCandidate(candidateWith())

    expect(screen.queryByText(noAccess)).toBeNull()
    expect(showButton(region('Identity'), 'identity details')).toBeTruthy()
    expect(showButton(region('Right to work'), 'right to work details')).toBeTruthy()
    expect(showButton(region('Tax and bank'), 'tax and bank details')).toBeTruthy()
    expect(showButton(region('Health declarations'), 'health declarations')).toBeTruthy()
    expect(screen.getByText('2 health answers need follow-up')).toBeTruthy()
    expect(region('Candidate').getByText('$••.•• per hour')).toBeTruthy()
  })
})

describe('AC-31.11 AC-31.13 a candidate with a group withheld', () => {
  it('Personal alone: no date of birth, address, visa expiry, tax and bank or signer IP; health and pay stay', async () => {
    signInAs('Admin', without('sensitive_data.read'))
    await openCandidate(candidateWith('Personal'))

    const identity = region('Identity')
    expect(identity.getByText('Date of birth and address')).toBeTruthy()
    expect(identity.getByText(noAccess)).toBeTruthy()
    expect(identity.queryByText('Date of birth')).toBeNull()
    expect(identity.getByText('Augusta')).toBeTruthy() // AC-31.24: legal names stay visible
    expect(identity.getByText('021 555 0100')).toBeTruthy()
    expect(showButton(identity, 'identity details')).toBeNull()
    const work = region('Right to work')
    expect(work.getByText('Work visa')).toBeTruthy()
    expect(work.getByText('Visa expiry date')).toBeTruthy()
    expect(work.getByText(noAccess)).toBeTruthy()
    expect(showButton(work, 'right to work details')).toBeNull()
    const tax = region('Tax and bank')
    expect(tax.getByText(noAccess)).toBeTruthy()
    expect(tax.queryByText('IRD number')).toBeNull()
    expect(showButton(tax, 'tax and bank details')).toBeNull()
    const sign = region('Signature')
    expect(sign.getByText(noAccess)).toBeTruthy()
    expect(sign.queryByText('203.0.113.7')).toBeNull()
    expect(showButton(region('Health declarations'), 'health declarations')).toBeTruthy()
    expect(screen.getByText('2 health answers need follow-up')).toBeTruthy()
    expect(region('Candidate').getByText('$••.•• per hour')).toBeTruthy()
  })

  it('Health alone: the health group says so, there is no follow-up alert, everything else is as with full access', async () => {
    signInAs('Admin', without('health.read'))
    await openCandidate(candidateWith('Health'))

    const health = region('Health declarations')
    expect(health.getByText(noAccess)).toBeTruthy()
    expect(showButton(health, 'health declarations')).toBeNull()
    expect(screen.queryByText(/health answers? needs? follow-up/)).toBeNull()
    expect(showButton(region('Identity'), 'identity details')).toBeTruthy()
    expect(showButton(region('Tax and bank'), 'tax and bank details')).toBeTruthy()
    expect(region('Candidate').getByText('$••.•• per hour')).toBeTruthy()
  })

  it('Pay alone: no rate in the header, "No access" in the details card, the other groups stay', async () => {
    signInAs('Admin', without('pay.read'))
    await openCandidate(candidateWith('Pay'))

    const card = region('Candidate')
    expect(card.getByText('No access')).toBeTruthy()
    expect(card.queryByText(/per hour/)).toBeNull()
    expect(screen.queryByText(/per hour/)).toBeNull()
    expect(screen.queryByText(noAccess)).toBeNull()
    expect(showButton(region('Identity'), 'identity details')).toBeTruthy()
    expect(showButton(region('Health declarations'), 'health declarations')).toBeTruthy()
  })

  it('all three withheld at once', async () => {
    signInAs('Admin', without('sensitive_data.read', 'health.read', 'pay.read'))
    await openCandidate(candidateWith('Personal', 'Health', 'Pay'))

    expect(screen.getAllByText(noAccess).length).toBeGreaterThanOrEqual(4)
    // The signature card keeps its own Show: the user agent stays visible to everyone (AC-31.24).
    expect(screen.queryByRole('button', { name: /^Show (?!signature)/ })).toBeNull()
  })

  it('"not provided" and "no access" stay distinct: a null value without withheld reads Not provided', async () => {
    signInAs('Admin')
    await openCandidate(detailOf({ status: 'PendingReview', dateOfBirthMasked: null, addressMasked: null, payRateSet: null, onboarding: { ...emptyAdminOnboarding, visaExpired: null }, withheld: [] }))

    expect(screen.queryByText(noAccess)).toBeNull()
    expect(screen.queryByText('No access')).toBeNull()
    expect(region('Identity').getAllByText('Not provided').length).toBeGreaterThan(0)
    expect(region('Candidate').getByText('Pay rate').nextSibling?.textContent).toBe('Not provided')
  })

  it('a null visaExpired shows no Expired badge', async () => {
    signInAs('Admin')
    await openCandidate(detailOf({ onboarding: { ...completeAdminOnboarding, visaExpiryMasked: '•• ••• 2026', visaExpired: null }, withheld: [] }))

    expect(region('Right to work').queryByText('Expired')).toBeNull()
  })
})

const employeeWith = (...groups: WithheldGroup[]) =>
  employeeDetailOf({
    lifecycleStatus: 'Active',
    payroll: { irdNumberMasked: '•••-•••-789', taxCodeProvided: true, kiwiSaverProvided: true, bankAccountMasked: '••-••••-•••••23-00', workRightsStatus: 'WorkVisa', visaExpiryMasked: '•• ••• 2027', visaExpired: false, visaExpiresSoon: false },
    ...(groups.includes('Personal') && {
      dateOfBirthMasked: null,
      addressMasked: null,
      payroll: { irdNumberMasked: null, taxCodeProvided: null, kiwiSaverProvided: null, bankAccountMasked: null, workRightsStatus: 'WorkVisa' as const, visaExpiryMasked: null, visaExpired: null, visaExpiresSoon: null },
    }),
    withheld: groups,
  })

async function openEmployee(detail: ReturnType<typeof employeeDetailOf>) {
  serveEmployeeDetail(detail)
  renderApp(`/app/employees/${employeeId}`)
  await screen.findByRole('heading', { name: 'Noor Khan', level: 1 })
}

describe('AC-31.11 AC-31.13 an employee with Personal withheld', () => {
  it('full access: Show buttons on the personal and payroll cards, no note (AC-31.14)', async () => {
    signInAs('Admin')
    await openEmployee(employeeWith())

    expect(screen.queryByText(noAccess)).toBeNull()
    expect(showButton(region('Personal details'), 'personal details')).toBeTruthy()
    expect(showButton(region('Payroll & right to work'), 'tax and bank details')).toBeTruthy()
  })

  it('the personal card, the payroll card and the right-to-work group show the note with no Show button', async () => {
    signInAs('Admin', without('sensitive_data.read'))
    await openEmployee(employeeWith('Personal'))

    const personal = region('Personal details')
    expect(personal.getByText('Date of birth and address')).toBeTruthy()
    expect(personal.getAllByText(noAccess)).toHaveLength(1)
    expect(showButton(personal, 'personal details')).toBeNull()
    const payroll = region('Payroll & right to work')
    expect(payroll.getByText('Work visa')).toBeTruthy()
    expect(payroll.getByText('Visa expiry date')).toBeTruthy()
    expect(payroll.getAllByText(noAccess)).toHaveLength(2)
    expect(payroll.queryByRole('button', { name: /^Show / })).toBeNull()
    expect(payroll.queryByText('IRD number')).toBeNull()
  })

  it('"not provided" stays distinct: an employee without a date of birth reads Not provided, not the note', async () => {
    signInAs('Admin')
    await openEmployee(employeeDetailOf({ dateOfBirthMasked: null, addressMasked: null, withheld: [] }))

    expect(region('Personal details').getAllByText('Not provided')).toHaveLength(2)
    expect(screen.queryByText(noAccess)).toBeNull()
  })
})
