import { fireEvent, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { employeeDetailOf } from '@/test/employees'
import { choose, editRightToWork, enterDate, gone, openRightToWork, payroll, save } from '@/test/right-to-work'
import { shows } from '@/test/sensitive'
import { nzToday } from '@/features/hr/shared/nz-today'
import { shiftYears } from '@/features/hr/shared/visa-date'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

// The form library fills in the loaded date in an effect, just after the field is there, so the value is waited for.
const showsDate = (dialog: Awaited<ReturnType<typeof editRightToWork>>, value: string) =>
  waitFor(() => expect(dialog.getByLabelText<HTMLInputElement>('Visa expiry date').value).toBe(value))

describe('edit right to work', () => {
  it('AC-56.1 AC-56.5 offers it when nothing is recorded, asks for a date only for visas and loads nothing', async () => {
    const { card } = await openRightToWork({ payroll: null })
    const dialog = await editRightToWork(card)

    expect(dialog.getByText('What you checked for Noor Khan. Keep a copy of the visa under Documents.')).toBeTruthy()
    expect(dialog.queryByLabelText('Visa expiry date')).toBeNull()
    choose(dialog, 'StudentVisa')
    expect(dialog.getByLabelText('Visa expiry date')).toBeTruthy()
    expect(dialog.getByText(/^For an interim visa, enter the latest day/)).toBeTruthy()
    choose(dialog, 'NzCitizen')
    expect(dialog.queryByLabelText('Visa expiry date')).toBeNull()
    expect(shows.calls).toEqual([])
  })

  it('AC-56.2 saves the status and date with the version, and the page follows', async () => {
    const { card, server } = await openRightToWork({ payroll: null }, () => {
      server.detail = employeeDetailOf({ version: 2, payroll: payroll({ visaExpiryMasked: '•• ••• 2029', visaExpiresSoon: true }) })
      return { status: 200, body: server.detail }
    })
    const dialog = await editRightToWork(card)

    choose(dialog, 'WorkVisa')
    enterDate(dialog, '2029-02-20')
    save(dialog)

    await gone()
    expect(server.sent).toEqual([{ workRightsStatus: 'WorkVisa', visaExpiryDate: '2029-02-20', version: 1 }])
    expect(await card.findByText('•• ••• 2029')).toBeTruthy()
    expect(card.getByText('Expires soon')).toBeTruthy()
  })

  it('AC-56.3 requires a status and, for a visa, a date, and sends nothing', async () => {
    const { card, server } = await openRightToWork({ payroll: null })
    const dialog = await editRightToWork(card)

    save(dialog)
    expect(await dialog.findByText('Choose the right to work status.')).toBeTruthy()
    choose(dialog, 'WorkVisa')
    save(dialog)
    expect(await dialog.findByText('Visa expiry date is required.')).toBeTruthy()
    expect(server.sent).toEqual([])
  })

  it('AC-56.3 sends no date for a status without expiry, which removes the stored one', async () => {
    const { card, server } = await openRightToWork({ payroll: payroll() })
    const dialog = await editRightToWork(card)
    await dialog.findByLabelText('Right to work status')

    choose(dialog, 'NzResident')
    save(dialog)

    await gone()
    expect(server.sent).toEqual([{ workRightsStatus: 'NzResident', visaExpiryDate: null, version: 1 }])
  })

  it.each(['workRightsStatus', 'visaExpiryDate'])('AC-56.3 shows a server message under %s at the field', async (key) => {
    const { card } = await openRightToWork({ payroll: null }, () => ({ status: 400, body: { errors: { [key]: ['Refused by the server.'] } } }))
    const dialog = await editRightToWork(card)
    choose(dialog, 'WorkVisa')
    enterDate(dialog, '2029-02-20')

    save(dialog)

    expect(await dialog.findByText('Refused by the server.')).toBeTruthy()
    expect(dialog.getByLabelText(key === 'visaExpiryDate' ? 'Visa expiry date' : 'Right to work status').getAttribute('aria-invalid')).toBe('true')
  })

  it('AC-56.4 accepts a past date with a note, and refuses one more than 10 years away', async () => {
    const { card, server } = await openRightToWork({ payroll: null })
    const dialog = await editRightToWork(card)
    choose(dialog, 'WorkVisa')

    enterDate(dialog, shiftYears(nzToday(), 11))
    save(dialog)
    expect(await dialog.findByText('Check the year: the date must be within 10 years of today.')).toBeTruthy()
    expect(server.sent).toEqual([])
    expect(dialog.queryByText('This date has passed')).toBeNull()

    enterDate(dialog, shiftYears(nzToday(), -1))
    expect(await dialog.findByText('This date has passed')).toBeTruthy()
    expect(dialog.getByText('The visa counts as expired.')).toBeTruthy()
    save(dialog)
    await gone()
    expect(server.sent).toHaveLength(1)
  })

  it('AC-56.5 offers nothing to save while the stored date loads', async () => {
    const { card } = await openRightToWork({ payroll: payroll() })
    const answer = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation((input, init) =>
      (input as Request).url.endsWith('/personal-details') ? new Promise<Response>(() => undefined) : answer(input, init),
    )

    const dialog = await editRightToWork(card)

    expect(dialog.getByRole('status').textContent).toBe('Loading the visa expiry date…')
    expect(dialog.queryByRole('button', { name: 'Save' })).toBeNull()
    expect(dialog.queryByLabelText('Right to work status')).toBeNull()
  })

  it('AC-56.5 loads the stored date, logged as "Edit right to work", before anything can be saved', async () => {
    const { card } = await openRightToWork({ payroll: payroll() })
    const dialog = await editRightToWork(card)

    await showsDate(dialog, '2027-06-30')
    expect(shows.calls).toEqual(['RightToWork EditRightToWork'])
    expect(dialog.getByRole('button', { name: 'Save' })).toBeTruthy()
  })

  it('AC-56.5 offers Retry and no Save when the date cannot be loaded', async () => {
    const { card } = await openRightToWork({ payroll: payroll() })
    shows.fail = true
    const dialog = await editRightToWork(card)

    expect(await dialog.findByText('The visa expiry date could not be loaded.')).toBeTruthy()
    expect(dialog.queryByRole('button', { name: 'Save' })).toBeNull()
    expect(dialog.queryByLabelText('Right to work status')).toBeNull()
    shows.fail = false
    fireEvent.click(dialog.getByRole('button', { name: 'Retry' }))
    await showsDate(dialog, '2027-06-30')
  })
})
