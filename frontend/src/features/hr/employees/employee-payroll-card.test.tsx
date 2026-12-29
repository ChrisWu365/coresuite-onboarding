import { cleanup, fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import { shows } from '@/test/sensitive'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function open(over: Parameters<typeof employeeDetailOf>[0]) {
  serveEmployeeDetail(employeeDetailOf(over))
  renderApp(`/app/employees/${detailId}`)
  await screen.findByRole('heading', { name: 'Noor Khan' })
  return within(screen.getByRole('region', { name: 'Payroll & right to work' }))
}

const masked = {
  irdNumberMasked: '•••-•••-789',
  taxCodeProvided: true,
  kiwiSaverProvided: true,
  bankAccountMasked: '••-••••-•••••23-00',
  workRightsStatus: 'WorkVisa' as const,
  visaExpiryMasked: '•• ••• 2027',
  visaExpired: false,
  visaExpiresSoon: false,
}
const nothing = { irdNumberMasked: null, taxCodeProvided: null, kiwiSaverProvided: null, bankAccountMasked: null, workRightsStatus: 'NzCitizen' as const, visaExpiryMasked: null, visaExpired: false, visaExpiresSoon: false }

describe('payroll and right-to-work card', () => {
  it('AC-17.15a AC-41.3 AC-56.1 shows the copied details the way the candidate page does, masked until Show, tax and bank read-only', async () => {
    const card = await open({ lifecycleStatus: 'Active', payroll: masked })

    expect(card.getByText('Work visa')).toBeTruthy()
    expect(card.getByText('•••-•••-789')).toBeTruthy()
    expect(card.getAllByText('•••')).toHaveLength(2) // tax code and KiwiSaver are only "provided" (AC-41.3)
    expect(card.queryByText('M SL')).toBeNull()
    expect(card.queryByRole('textbox')).toBeNull()
    expect(card.getAllByRole('button').every((button) => /^(Show|Hide) |^Edit right to work$/.test(button.getAttribute('aria-label') ?? ''))).toBe(true)
    const taxAndBank = within(card.getByRole('region', { name: 'Tax and bank' }))
    expect(taxAndBank.getByText('Read-only')).toBeTruthy()
    expect(taxAndBank.getAllByRole('button').map((button) => button.getAttribute('aria-label'))).toEqual(['Show tax and bank details'])
  })

  it('AC-41.2 shows the details masked again after leaving the page and coming back, and asks the server on every Show', async () => {
    const first = await open({ payroll: masked })
    fireEvent.click(first.getByRole('button', { name: 'Show tax and bank details' }))
    expect(await first.findByText('049091850')).toBeTruthy()
    cleanup()

    const second = await open({ payroll: masked })
    expect(second.getByText('•••-•••-789')).toBeTruthy()
    expect(second.queryByText('049091850')).toBeNull()
    fireEvent.click(second.getByRole('button', { name: 'Show tax and bank details' }))
    expect(await second.findByText('049091850')).toBeTruthy()
    expect(shows.calls).toEqual(['TaxAndBank Show', 'TaxAndBank Show'])
  })

  it('AC-41.2 reveals visa expiry, tax and bank each on its own button and masks them again on Hide', async () => {
    const card = await open({ payroll: masked })

    expect(card.getByText('•• ••• 2027')).toBeTruthy()
    expect(card.getByText('••-••••-•••••23-00')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Show tax and bank details' }))
    expect(await card.findByText('049091850')).toBeTruthy()
    expect(card.getByText('12-3456-7890123-000')).toBeTruthy()
    expect(card.getByText('M SL')).toBeTruthy()
    expect(card.getByText('•• ••• 2027')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Show right to work details' }))
    expect(await card.findByText('30 Jun 2027')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Hide tax and bank details' }))
    expect(card.getByText('•••-•••-789')).toBeTruthy()
  })

  it('AC-41.6 leaves the group hidden with Try again when Show fails', async () => {
    const card = await open({ payroll: masked })
    shows.fail = true

    fireEvent.click(card.getByRole('button', { name: 'Show tax and bank details' }))

    expect((await card.findByRole('alert')).textContent).toContain('The details could not be loaded.')
    expect(card.getByText('•••-•••-789')).toBeTruthy()
    expect(card.getByRole('button', { name: 'Try again' })).toBeTruthy()
  })

  it('AC-28.4 offers no Show button when there is nothing to mask', async () => {
    const card = await open({ payroll: nothing })

    expect(card.queryByRole('button', { name: /^Show / })).toBeNull()
  })

  it('AC-17.15a hides the visa expiry and rate for a citizen and marks absent values as not provided', async () => {
    const card = await open({ payroll: nothing })

    expect(card.getByText('New Zealand citizen')).toBeTruthy()
    expect(card.queryByText('Visa expiry date')).toBeNull()
    expect(card.queryByText('KiwiSaver rate')).toBeNull()
    expect(card.getByText('No payroll details were recorded for this employee.')).toBeTruthy() // AC-56.21
  })

  it.each([
    [true, true],
    [false, false],
  ])('AC-17.15a highlights the visa as expired only when it is (visaExpired %s)', async (visaExpired, flagged) => {
    const card = await open({ payroll: { ...nothing, workRightsStatus: 'WorkVisa', visaExpiryMasked: '•• ••• 2026', visaExpired } })

    expect(card.queryByText('Expired') !== null).toBe(flagged)
  })

  it('AC-56.1 AC-56.17 AC-56.21 offers Edit and says what is not recorded when nothing is', async () => {
    const card = await open({ payroll: null })

    expect(card.getByText('Not recorded')).toBeTruthy()
    expect(card.getByText('No payroll details were recorded for this employee.')).toBeTruthy()
    expect(card.getByRole('button', { name: 'Edit right to work' })).toBeTruthy()
    expect(card.queryByText(/To enter it, a member needs access/)).toBeNull()
  })

  it.each([
    ['sensitive_data.read', ['employees.read', 'sensitive_data.read']],
    ['employees.manage', ['employees.read', 'employees.manage']],
  ] as const)('AC-56.6 AC-56.17 offers no Edit with only %s and says which access is needed', async (_only, permissions) => {
    signInAs('Member', permissions)
    const card = await open({ payroll: null })

    expect(card.queryByRole('button', { name: 'Edit right to work' })).toBeNull()
    expect(card.getByText('To enter it, a member needs access to manage employees and to personal details.')).toBeTruthy()
  })

  it.each([null, masked])('AC-56.21 says tax and bank are not accessible without personal details, recorded or not', async (payroll) => {
    const card = await open({ payroll, withheld: ['Personal'] })

    const taxAndBank = within(card.getByRole('region', { name: 'Tax and bank' }))
    expect(taxAndBank.getByText('You do not have access to these details')).toBeTruthy()
    expect(card.queryByText('No payroll details were recorded for this employee.')).toBeNull()
    expect(card.queryByRole('button', { name: 'Edit right to work' })).toBeNull()
  })

  it.each([
    [true, true],
    [false, false],
    [null, false],
  ])('AC-56.14 marks the visa as expiring soon only when the server says so (%s)', async (visaExpiresSoon, flagged) => {
    const card = await open({ payroll: { ...masked, visaExpiresSoon } })

    expect(card.queryByText('Expires soon') !== null).toBe(flagged)
  })
})

describe('AC-17.13 the employee page has no activation', () => {
  it.each(['OnboardingInProgress', 'Active'] as const)('offers no Activate action for a %s employee', async (lifecycleStatus) => {
    await open({ lifecycleStatus })

    expect(screen.queryByRole('button', { name: /^Activate/ })).toBeNull()
  })
})
