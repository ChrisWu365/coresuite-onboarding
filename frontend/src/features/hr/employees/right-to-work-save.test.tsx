import { fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { employeeDetailOf } from '@/test/employees'
import { choose, editRightToWork, gone, openRightToWork, payroll, save } from '@/test/right-to-work'
import { signInAs } from '@/test/roles'
import { shows } from '@/test/sensitive'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('saving the right to work', () => {
  it('AC-56.6 keeps the dialog with the refusal when the permission was taken away', async () => {
    const { card } = await openRightToWork({ payroll: null }, () => {
      signInAs('Member', ['employees.read'])
      return { status: 403, body: { reason: 'permission_denied' } }
    })
    const dialog = await editRightToWork(card)
    choose(dialog, 'NzCitizen')

    save(dialog)

    expect(await dialog.findByText('You do not have permission to do this.')).toBeTruthy()
    await waitFor(() => expect(card.queryByRole('button', { name: 'Edit right to work', hidden: true })).toBeNull())
    expect(screen.getByRole('dialog', { name: 'Edit right to work' })).toBeTruthy()
  })

  it('keeps the dialog open with a message when the save fails', async () => {
    const { card } = await openRightToWork({ payroll: null }, () => ({ status: 500 }))
    const dialog = await editRightToWork(card)
    choose(dialog, 'NzCitizen')

    save(dialog)

    expect(await dialog.findByText('Nothing was changed. Try again.')).toBeTruthy()
  })

  it('AC-56.9 sends the version the dialog opened with, even after the page was refetched', async () => {
    const { card, server } = await openRightToWork({ payroll: null })
    const dialog = await editRightToWork(card)
    choose(dialog, 'NzCitizen')
    server.detail = employeeDetailOf({ version: 2, payroll: payroll() })
    const reads = server.reads

    fireEvent(window, new Event('visibilitychange'))
    expect(await card.findByText('•• ••• 2027')).toBeTruthy()
    expect(server.reads).toBeGreaterThan(reads)
    save(dialog)

    await gone()
    expect(server.sent).toEqual([{ workRightsStatus: 'NzCitizen', visaExpiryDate: null, version: 1 }])
    expect(shows.calls).toEqual([])
  })

  it('AC-56.9 closes on 409, shows the current state and says nothing was saved', async () => {
    const { card, server } = await openRightToWork({ payroll: null }, () => {
      server.detail = employeeDetailOf({ version: 2, payroll: payroll({ workRightsStatus: 'NzResident', visaExpiryMasked: null }) })
      return { status: 409, body: { errors: { version: ['Changed.'] } } }
    })
    const dialog = await editRightToWork(card)
    choose(dialog, 'NzCitizen')

    save(dialog)

    await gone()
    expect((await card.findByRole('alert')).textContent).toContain('This employee was changed after you opened the page')
    expect(card.getByRole('alert').textContent).toContain('Nothing was saved.')
    expect(await card.findByText('New Zealand resident')).toBeTruthy()
  })

  it('AC-56.10 asks before typed input is lost', async () => {
    const { card } = await openRightToWork({ payroll: null })
    const dialog = await editRightToWork(card)
    choose(dialog, 'NzCitizen')

    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))

    expect(await screen.findByRole('button', { name: 'Discard changes' })).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Discard changes' }))
    await gone()
  })

  it('AC-56.10 closes without asking when the loaded values were not changed', async () => {
    const { card } = await openRightToWork({ payroll: payroll() })
    const dialog = await editRightToWork(card)
    await dialog.findByLabelText('Visa expiry date')

    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))

    await gone()
  })
})
