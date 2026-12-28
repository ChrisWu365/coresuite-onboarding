import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { emptyOnboarding } from '@/test/onboarding'
import { formAt as at, fill, next, serveWizard, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

describe('the tax and bank step', () => {
  async function open(extra: Parameters<typeof serveWizard>[1] = {}) {
    const wizard = serveWizard(at(['Identity', 'RightToWork']), extra)
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('IRD number')
    return wizard
  }

  function fillValid() {
    fill('IRD number', '49-091-850')
    fill('Tax code', 'M SL')
    fill('KiwiSaver', 'OptOut')
    fill('Bank account number', '12-3456-7890123-00')
  }

  it('AC-10.11 AC-10.14 shows the bank hint and rejects bad IRD and bank numbers without saving', async () => {
    const wizard = await open()
    expect(screen.getByText('For example 12-3456-7890123-00.')).toBeTruthy()
    fillValid()
    fill('IRD number', '49091851')
    fill('Bank account number', '12-3456')

    next()

    expect(await screen.findByText('This is not a valid IRD number.')).toBeTruthy()
    expect(screen.getByText('Enter the account as 12-3456-7890123-00.')).toBeTruthy()
    expect(wizard.saves()).toHaveLength(0)
  })

  it('AC-10.12 offers the IR330 codes', async () => {
    await open()
    const options = within(screen.getByLabelText('Tax code')).getAllByRole('option').map((option) => option.textContent)
    expect(options).toEqual(['Choose…', 'M', 'ME', 'M SL', 'ME SL', 'SB', 'S', 'SH', 'ST', 'SA', 'SB SL', 'S SL', 'SH SL', 'ST SL', 'SA SL', 'CAE', 'EDW', 'NSW', 'STC', 'WT'])
  })

  it('AC-10.13 asks for a rate only when enrolled, and offers 3.5 %', async () => {
    const wizard = await open()
    fillValid()
    expect(screen.queryByLabelText('KiwiSaver contribution rate')).toBeNull()

    fill('KiwiSaver', 'Enrolled')
    const rates = within(screen.getByLabelText('KiwiSaver contribution rate')).getAllByRole('option').map((option) => option.textContent)
    expect(rates).toEqual(['Choose…', '3 %', '3.5 %', '4 %', '6 %', '8 %', '10 %'])
    next()
    expect(await screen.findByText('Choose a contribution rate: 3, 3.5, 4, 6, 8 or 10 %.')).toBeTruthy()
    expect(wizard.saves()).toHaveLength(0)
  })

  it('AC-10.11 AC-10.13 saves the step with the rate as a number and opens the health step', async () => {
    const wizard = await open()
    fillValid()
    fill('KiwiSaver', 'Enrolled')
    fill('KiwiSaver contribution rate', '3.5')
    wizard.state.form = at(['Identity', 'RightToWork', 'TaxAndBank'])

    next()

    expect(await screen.findByText('Health declarations')).toBeTruthy()
    expect(wizard.saves()[0]!.path).toBe(`/api/public/candidates/${token}/tax-and-bank`)
    expect(wizard.saves()[0]!.body).toEqual({
      irdNumber: '49-091-850',
      taxCode: 'M SL',
      kiwiSaverStatus: 'Enrolled',
      kiwiSaverRate: 3.5,
      bankAccount: '12-3456-7890123-00',
    })
  })

  it('AC-10.13 sends no rate for a status that takes none', async () => {
    const wizard = await open()
    fillValid()

    next()

    await screen.findByText('Health declarations')
    expect(wizard.saves()[0]!.body).toMatchObject({ kiwiSaverStatus: 'OptOut', kiwiSaverRate: null })
  })

  it('AC-10.11 shows the server messages on their fields', async () => {
    await open({ step: () => ({ status: 400, body: { errors: { irdNumber: ['This is not a valid IRD number.'], bankAccount: ['Enter the account as 12-3456-7890123-00.'] } } }) })
    fillValid()

    next()

    expect(await screen.findByText('This is not a valid IRD number.')).toBeTruthy()
    expect(screen.getByText('Enter the account as 12-3456-7890123-00.')).toBeTruthy()
  })

  it('AC-10.5 shows the saved tax answers again, the IRD number in its 9-digit form', async () => {
    serveWizard(
      at(['Identity', 'RightToWork'], {
        onboarding: { ...emptyOnboarding, irdNumber: '049091850', taxCode: 'M', kiwiSaverStatus: 'Enrolled', kiwiSaverRate: 3.5, bankAccount: '12-3456-7890123-000' },
      }),
    )
    renderApp(`/onboard/${token}`)

    expect((await screen.findByLabelText<HTMLInputElement>('IRD number')).value).toBe('049091850')
    expect(screen.getByLabelText<HTMLSelectElement>('Tax code').value).toBe('M')
    expect(screen.getByLabelText<HTMLSelectElement>('KiwiSaver contribution rate').value).toBe('3.5')
    expect(screen.getByLabelText<HTMLInputElement>('Bank account number').value).toBe('12-3456-7890123-000')
  })
})
