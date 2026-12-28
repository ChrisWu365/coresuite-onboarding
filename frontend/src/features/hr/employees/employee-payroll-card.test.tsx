import { cleanup, fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { renderApp } from '@/test/render-app'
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
}
const nothing = { irdNumberMasked: null, taxCodeProvided: null, kiwiSaverProvided: null, bankAccountMasked: null, workRightsStatus: 'NzCitizen' as const, visaExpiryMasked: null, visaExpired: false }

describe('payroll and right-to-work card', () => {
  it('AC-17.15a AC-41.3 shows the copied details the way the candidate page does, read-only, masked until Show', async () => {
    const card = await open({ lifecycleStatus: 'Active', payroll: masked })

    expect(card.getByText('Work visa')).toBeTruthy()
    expect(card.getByText('•••-•••-789')).toBeTruthy()
    expect(card.getAllByText('•••')).toHaveLength(2) // tax code and KiwiSaver are only "provided" (AC-41.3)
    expect(card.queryByText('M SL')).toBeNull()
    expect(card.queryByRole('textbox')).toBeNull()
    expect(card.getAllByRole('button').every((button) => /^(Show|Hide) /.test(button.getAttribute('aria-label') ?? ''))).toBe(true) // read-only: the only buttons are reveal toggles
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

    expect(card.queryByRole('button')).toBeNull()
  })

  it('AC-17.15a hides the visa expiry and rate for a citizen and marks absent values as not provided', async () => {
    const card = await open({ payroll: nothing })

    expect(card.getByText('New Zealand citizen')).toBeTruthy()
    expect(card.queryByText('Visa expiry date')).toBeNull()
    expect(card.queryByText('KiwiSaver rate')).toBeNull()
    expect(card.getAllByText('Not provided').length).toBe(4)
  })

  it.each([
    [true, true],
    [false, false],
  ])('AC-17.15a highlights the visa as expired only when it is (visaExpired %s)', async (visaExpired, flagged) => {
    const card = await open({ payroll: { ...nothing, workRightsStatus: 'WorkVisa', visaExpiryMasked: '•• ••• 2026', visaExpired } })

    expect(card.queryByText('Expired') !== null).toBe(flagged)
  })

  it('shows an empty state when the employee has no payroll details', async () => {
    const card = await open({ payroll: null })

    expect(card.getByText('No payroll or right-to-work details were recorded for this employee.')).toBeTruthy()
  })
})

describe('AC-17.13 the employee page has no activation', () => {
  it.each(['OnboardingInProgress', 'Active'] as const)('offers no Activate action for a %s employee', async (lifecycleStatus) => {
    await open({ lifecycleStatus })

    expect(screen.queryByRole('button', { name: /^Activate/ })).toBeNull()
  })
})
