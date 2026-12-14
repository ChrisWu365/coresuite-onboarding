import { cleanup, fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function open(over: Parameters<typeof employeeDetailOf>[0]) {
  serveEmployeeDetail(employeeDetailOf(over))
  renderApp(`/employees/${detailId}`)
  await screen.findByRole('heading', { name: 'Noor Khan' })
  return within(screen.getByRole('region', { name: 'Payroll & right to work' }))
}

describe('payroll and right-to-work card', () => {
  it('AC-17.15a AC-28.1 shows the copied details the way the candidate page does, read-only, with the L1 values as they are', async () => {
    const card = await open({
      lifecycleStatus: 'Active',
      payroll: {
        irdNumber: '123-456-789',
        taxCode: 'M',
        kiwiSaverStatus: 'Enrolled',
        kiwiSaverRate: 4,
        bankAccount: '12-3456-7890123-00',
        workRightsStatus: 'WorkVisa',
        visaExpiryDate: '2027-03-01',
        visaExpired: false,
      },
    })

    expect(card.getByText('Work visa')).toBeTruthy()
    expect(card.getByText('M')).toBeTruthy()
    expect(card.getByText('Enrolled in KiwiSaver')).toBeTruthy()
    expect(card.getByText('4 %')).toBeTruthy()
    expect(card.queryByRole('textbox')).toBeNull()
    expect(card.getAllByRole('button').every((button) => /^(Show|Hide) /.test(button.getAttribute('aria-label') ?? ''))).toBe(true) // read-only: the only buttons are reveal toggles
  })

  it('AC-28.7 shows the details masked again after leaving the page and coming back', async () => {
    const payroll = { irdNumber: '123-456-789', taxCode: 'M', kiwiSaverStatus: null, kiwiSaverRate: null, bankAccount: '12-3456-7890123-00', workRightsStatus: 'NzCitizen' as const, visaExpiryDate: null, visaExpired: false }
    const first = await open({ payroll })
    fireEvent.click(first.getByRole('button', { name: 'Show tax and bank details' }))
    expect(first.getByText('123-456-789')).toBeTruthy()
    cleanup()

    const second = await open({ payroll })
    expect(second.getByText('•••-•••-789')).toBeTruthy()
    expect(second.queryByText('123-456-789')).toBeNull()
  })

  it('AC-28.2 AC-28.5 masks visa expiry, IRD and bank account, each group revealing and re-masking on its own button', async () => {
    const card = await open({
      payroll: {
        irdNumber: '123-456-789',
        taxCode: 'M',
        kiwiSaverStatus: 'Enrolled',
        kiwiSaverRate: 4,
        bankAccount: '12-3456-7890123-00',
        workRightsStatus: 'WorkVisa',
        visaExpiryDate: '2027-03-01',
        visaExpired: false,
      },
    })

    expect(card.getByText('•• ••• 2027')).toBeTruthy()
    expect(card.getByText('•••-•••-789')).toBeTruthy()
    expect(card.getByText('••-••••-•••••23-00')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Show tax and bank details' }))
    expect(card.getByText('123-456-789')).toBeTruthy()
    expect(card.getByText('12-3456-7890123-00')).toBeTruthy()
    expect(card.getByText('•• ••• 2027')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Show right to work details' }))
    expect(card.getByText('1 Mar 2027')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Hide tax and bank details' }))
    expect(card.getByText('•••-•••-789')).toBeTruthy()
  })

  it('AC-28.4 offers no Show button when there is nothing to mask', async () => {
    const card = await open({
      payroll: { irdNumber: null, taxCode: 'M', kiwiSaverStatus: null, kiwiSaverRate: null, bankAccount: null, workRightsStatus: 'NzCitizen', visaExpiryDate: null, visaExpired: false },
    })

    expect(card.queryByRole('button')).toBeNull()
  })

  it('AC-17.15a hides the visa expiry and rate for a citizen and marks absent values as not provided', async () => {
    const card = await open({
      payroll: {
        irdNumber: null,
        taxCode: null,
        kiwiSaverStatus: null,
        kiwiSaverRate: null,
        bankAccount: null,
        workRightsStatus: 'NzCitizen',
        visaExpiryDate: null,
        visaExpired: false,
      },
    })

    expect(card.getByText('New Zealand citizen')).toBeTruthy()
    expect(card.queryByText('Visa expiry date')).toBeNull()
    expect(card.queryByText('KiwiSaver rate')).toBeNull()
    expect(card.getAllByText('Not provided').length).toBe(4)
  })

  it.each([
    [true, true],
    [false, false],
  ])('AC-17.15a highlights the visa as expired only when it is (visaExpired %s)', async (visaExpired, flagged) => {
    const card = await open({
      payroll: {
        irdNumber: null,
        taxCode: null,
        kiwiSaverStatus: null,
        kiwiSaverRate: null,
        bankAccount: null,
        workRightsStatus: 'WorkVisa',
        visaExpiryDate: visaExpired ? '2026-01-01' : '2999-01-01',
        visaExpired,
      },
    })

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
