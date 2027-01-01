import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { employeeDetailOf } from '@/test/employees'
import { conflict, holdPosts, offboardingCalls, open, type Write } from '@/test/offboarding'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})
afterEach(() => vi.restoreAllMocks())

async function openStartDialog(write?: Write, over: Parameters<typeof employeeDetailOf>[0] = {}) {
  const api = await open(over, write)
  fireEvent.click(screen.getByRole('button', { name: 'Start offboarding' }))
  const dialog = await screen.findByRole('dialog', {
    name: 'Start offboarding',
    description: 'The employee stays in the system until the offboarding is completed.',
  })
  return { api, dialog }
}
const submitStart = (dialog: HTMLElement) => fireEvent.click(within(dialog).getByRole('button', { name: 'Start offboarding' }))
const setDate = (dialog: HTMLElement, value: string) =>
  fireEvent.change(within(dialog).getByLabelText('Last day'), { target: { value } })

describe('visibility per status', () => {
  it.each(['OnboardingInProgress', 'Active'] as const)('offers Start offboarding for a %s employee only', async (lifecycleStatus) => {
    await open({ lifecycleStatus })

    expect(screen.getByRole('button', { name: 'Start offboarding' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Complete offboarding' })).toBeNull()
  })

  it('offers Complete offboarding for an OffboardingInProgress employee only', async () => {
    await open({ lifecycleStatus: 'OffboardingInProgress' })

    expect(screen.getByRole('button', { name: 'Complete offboarding' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Start offboarding' })).toBeNull()
  })

  it('offers neither for an Inactive employee', async () => {
    await open({ lifecycleStatus: 'Inactive' })

    expect(screen.queryByRole('button', { name: /offboarding/ })).toBeNull()
  })
})

describe('offboarding details', () => {
  it('shows the offboarding date, end date and notes when present', async () => {
    await open({
      lifecycleStatus: 'Inactive',
      offboardingDate: '2026-12-20',
      endDate: '2026-12-21',
      offboardingNotes: 'Moving overseas',
    })

    expect(screen.getByText('Last day')).toBeTruthy()
    expect(screen.getByText('End date')).toBeTruthy()
    expect(screen.getByText('Moving overseas')).toBeTruthy()
  })

  it('hides them when absent', async () => {
    await open()

    expect(screen.queryByText('Last day')).toBeNull()
    expect(screen.queryByText('End date')).toBeNull()
    expect(screen.queryByText('Offboarding notes')).toBeNull()
  })
})

describe('start offboarding', () => {
  it('requires a date without calling the server', async () => {
    const { api, dialog } = await openStartDialog()

    submitStart(dialog)

    expect((await within(dialog).findByText('Enter the last day.')).textContent).toBeTruthy()
    expect(offboardingCalls(api)).toHaveLength(0)
  })

  it('rejects notes over 2000 characters', async () => {
    const { api, dialog } = await openStartDialog()
    setDate(dialog, '2026-12-20')
    fireEvent.change(within(dialog).getByLabelText('Notes (optional)'), { target: { value: 'x'.repeat(2001) } })

    submitStart(dialog)

    expect((await within(dialog).findByText('The notes can be at most 2000 characters.')).textContent).toBeTruthy()
    expect(offboardingCalls(api)).toHaveLength(0)
  })

  it('posts the date and notes and shows the new status', async () => {
    const { api, dialog } = await openStartDialog(() => {
      api.set(employeeDetailOf({ lifecycleStatus: 'OffboardingInProgress', offboardingDate: '2026-12-20' }))
      return { status: 200 }
    })
    setDate(dialog, '2026-12-20')
    fireEvent.change(within(dialog).getByLabelText('Notes (optional)'), { target: { value: 'Resigned' } })

    submitStart(dialog)

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(offboardingCalls(api)[0]!.body).toEqual({ offboardingDate: '2026-12-20', notes: 'Resigned' })
    await waitFor(() => expect(screen.getByText('Offboarding in progress')).toBeTruthy())
    expect(screen.getByRole('button', { name: 'Complete offboarding' })).toBeTruthy()
  })

  it('sends null notes when they are blank', async () => {
    const { api, dialog } = await openStartDialog(undefined, { lifecycleStatus: 'Active' })
    setDate(dialog, '2026-12-20')

    submitStart(dialog)

    await waitFor(() => expect(offboardingCalls(api)).toHaveLength(1))
    expect(offboardingCalls(api)[0]!.body).toEqual({ offboardingDate: '2026-12-20', notes: null })
  })

  it('closes the dialog on a 409 and keeps the message beside the actions after the status moved on', async () => {
    const message = 'The employee cannot be offboarded from its current status.'
    const { api, dialog } = await openStartDialog(() => {
      api.set(employeeDetailOf({ lifecycleStatus: 'Inactive' }))
      return conflict(message)
    })
    setDate(dialog, '2026-12-20')

    submitStart(dialog)

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    await waitFor(() => expect(screen.getByText('Inactive')).toBeTruthy())
    expect(screen.getByRole('alert').textContent).toBe(message)
    expect(screen.queryByRole('button', { name: /offboarding/ })).toBeNull()
  })

  it('shows a 404 as the generic message and keeps the dialog usable', async () => {
    const { dialog } = await openStartDialog(() => ({ status: 404, body: { title: 'Not Found' } }))
    setDate(dialog, '2026-12-20')

    submitStart(dialog)

    expect((await within(dialog).findByRole('alert')).textContent).toBe('The action failed. Please try again.')
    expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Start offboarding' }).disabled).toBe(false)
  })

  it('shows a failed request as the generic message and re-enables the buttons', async () => {
    const { dialog } = await openStartDialog(() => ({ status: 500, body: { title: 'Boom' } }))
    setDate(dialog, '2026-12-20')

    submitStart(dialog)

    expect((await within(dialog).findByRole('alert')).textContent).toBe('The action failed. Please try again.')
    expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Start offboarding' }).disabled).toBe(false)
    expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(false)
  })

  it('stays open with disabled buttons while pending and posts once on a double click', async () => {
    const { api, dialog } = await openStartDialog()
    const release = holdPosts()
    setDate(dialog, '2026-12-20')

    submitStart(dialog)
    await waitFor(() => expect(within(dialog).getByRole('button', { name: 'Starting…' })).toBeTruthy())
    fireEvent.click(within(dialog).getByRole('button', { name: 'Starting…' }))

    expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Starting…' }).disabled).toBe(true)
    expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(true)
    release()
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(offboardingCalls(api)).toHaveLength(1)
  })

  it('maps a 400 onto the fields', async () => {
    const { dialog } = await openStartDialog(() => ({
      status: 400,
      body: { title: 'Bad', errors: { offboardingDate: ['Date is invalid.'], notes: ['Notes are invalid.'] } },
    }))
    setDate(dialog, '2026-12-20')

    submitStart(dialog)

    expect((await within(dialog).findByText('Date is invalid.')).textContent).toBeTruthy()
    expect(within(dialog).getByText('Notes are invalid.')).toBeTruthy()
  })

  it('AC-26.16 shows the offboarding_before_start error on the date field and keeps the dialog open', async () => {
    const message = "The last day cannot be before the employee's start date."
    const { dialog } = await openStartDialog(() => ({
      status: 400,
      body: { title: 'Bad', code: 'offboarding_before_start', errors: { offboardingDate: [message] } },
    }))
    setDate(dialog, '2026-01-01')

    submitStart(dialog)

    expect((await within(dialog).findByText(message)).getAttribute('role')).toBe('alert')
    expect(screen.getByRole('dialog')).toBeTruthy()
  })

  it('closes on Cancel', async () => {
    const { dialog } = await openStartDialog()

    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })
})
