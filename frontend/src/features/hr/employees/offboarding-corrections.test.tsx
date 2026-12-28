import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId } from '@/test/employees'
import { conflict, open, type Write } from '@/test/offboarding'
import { permissionsOf, signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})
afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
})

const offboarding = { lifecycleStatus: 'OffboardingInProgress' as const, offboardingDate: '2026-12-23' }

async function openDialog(name: string, write?: Write) {
  const api = await open(offboarding, write)
  fireEvent.click(screen.getByRole('button', { name }))
  return { api, dialog: within(await screen.findByRole('dialog', { name })) }
}

describe('offboarding corrections: visibility', () => {
  it.each(['OnboardingInProgress', 'Active', 'Inactive'] as const)('AC-46.29 offers neither for %s', async (lifecycleStatus) => {
    await open({ lifecycleStatus })

    expect(screen.queryByRole('button', { name: /Cancel offboarding|Change last day/ })).toBeNull()
  })

  it('AC-46.31 offers neither without employees.manage', async () => {
    signInAs('Admin', permissionsOf.Admin.filter((permission) => permission !== 'employees.manage'))
    await open(offboarding)

    expect(screen.queryByRole('button', { name: /Cancel offboarding|Change last day/ })).toBeNull()
  })

  it('AC-46.28 the offboarding card labels the date "Last day"', async () => {
    await open(offboarding)

    expect(screen.getByText('Last day')).toBeTruthy()
  })
})

describe('cancel offboarding', () => {
  it('AC-46.26 AC-46.27 confirms with the H&S warning and posts', async () => {
    const { api, dialog } = await openDialog('Cancel offboarding')

    expect(dialog.getByText(/H&S documents assigned to others during the offboarding were not assigned to Noor Khan/)).toBeTruthy()
    expect(dialog.getByText(/Noor Khan goes back to the status they had before\./)).toBeTruthy()
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel offboarding' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()[0]!.path).toBe(`/api/admin/employees/${detailId}/offboarding/cancel`)
  })

  it('AC-46.26 Keep offboarding sends nothing', async () => {
    const { api, dialog } = await openDialog('Cancel offboarding')

    fireEvent.click(dialog.getByRole('button', { name: 'Keep offboarding' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()).toHaveLength(0)
  })

  it('AC-46.29 on a 409 closes the dialog and shows the message', async () => {
    const { dialog } = await openDialog('Cancel offboarding', () => conflict('Already completed.'))

    fireEvent.click(dialog.getByRole('button', { name: 'Cancel offboarding' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Already completed.')
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('keeps another failure in the dialog', async () => {
    const { dialog } = await openDialog('Cancel offboarding', () => ({ status: 500 }))

    fireEvent.click(dialog.getByRole('button', { name: 'Cancel offboarding' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
  })
})

describe('change last day', () => {
  const setDay = (dialog: Pick<typeof screen, 'getByLabelText' | 'getByRole'>, value: string) => fireEvent.change(dialog.getByLabelText('Last day'), { target: { value } })
  const save = (dialog: Pick<typeof screen, 'getByLabelText' | 'getByRole'>) => fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

  it('AC-46.28 starts at the saved date and puts the new one', async () => {
    const { api, dialog } = await openDialog('Change last day')

    expect(dialog.getByLabelText<HTMLInputElement>('Last day').value).toBe('2026-12-23')
    setDay(dialog, '2027-01-15')
    save(dialog)

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()[0]!.method).toBe('PUT')
    expect(api.writes()[0]!.path).toBe(`/api/admin/employees/${detailId}/offboarding`)
  })

  it('AC-46.28 needs a date', async () => {
    const { api, dialog } = await openDialog('Change last day')

    setDay(dialog, '')
    save(dialog)

    expect(await dialog.findByText('Enter the last day.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)
  })

  it('AC-46.28 shows the server rule under the date', async () => {
    const { dialog } = await openDialog('Change last day', () => ({ status: 400, body: { title: 'Bad', errors: { offboardingDate: ['Before the start date.'] } } }))

    save(dialog)

    expect(await dialog.findByText('Before the start date.')).toBeTruthy()
    expect(dialog.getByLabelText('Last day').getAttribute('aria-invalid')).toBe('true')
  })

  it('AC-46.29 on a 409 closes the dialog and shows the message', async () => {
    const { dialog } = await openDialog('Change last day', () => conflict('Already completed.'))

    save(dialog)

    expect((await screen.findByRole('alert')).textContent).toBe('Already completed.')
    expect(screen.queryByRole('dialog')).toBeNull()
  })
})

describe('AC-46.34 the last day has passed', () => {
  // 2026-12-23T11:30Z is already 24 December in New Zealand.
  const at = (iso: string) => vi.useFakeTimers({ now: new Date(iso), toFake: ['Date'] })

  it('shows the day after, by the New Zealand calendar', async () => {
    at('2026-12-23T11:30:00Z')
    await open(offboarding)

    expect(screen.getByText('The last day has passed')).toBeTruthy()
    expect(screen.getByText(/Noor Khan’s last day was 23 Dec 2026\. Complete the offboarding, change the last day or cancel it\./)).toBeTruthy()
  })

  it('does not show on the last day itself', async () => {
    at('2026-12-23T10:30:00Z')
    await open(offboarding)

    expect(screen.queryByText('The last day has passed')).toBeNull()
  })

  it('does not show for an inactive employee', async () => {
    at('2026-12-30T00:00:00Z')
    await open({ lifecycleStatus: 'Inactive', offboardingDate: '2026-12-23' })

    expect(screen.queryByText('The last day has passed')).toBeNull()
  })
})

describe('AC-46.26 AC-46.28 history', () => {
  it('words a cancellation and a changed last day', async () => {
    const row = (action: string, reason: string) => ({ action, fromStatus: null, toStatus: null, reason, actor: 'admin', occurredAt: '2026-12-09T00:00:00Z' })
    await open({ history: [row('OffboardingDateChanged', '2026-12-23 to 2026-12-30'), row('OffboardingCancelled', '2026-12-30')] })

    const texts = within(screen.getByRole('list', { name: 'History' })).getAllByRole('listitem').map((item) => item.textContent ?? '')
    expect(texts[0]).toContain('Last day changed23 Dec 2026 to 30 Dec 2026')
    expect(texts[1]).toContain('Offboarding cancelledPlanned last day 30 Dec 2026')
  })
})
