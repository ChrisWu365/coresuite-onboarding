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

describe('complete offboarding', () => {
  async function openComplete(write?: Write) {
    const api = await open({ lifecycleStatus: 'OffboardingInProgress' }, write)
    fireEvent.click(screen.getByRole('button', { name: 'Complete offboarding' }))
    const dialog = await screen.findByRole('dialog', { name: 'Complete offboarding' })
    return { api, dialog }
  }
  const confirm = (dialog: HTMLElement) => fireEvent.click(within(dialog).getByRole('button', { name: 'Confirm completion' }))

  it('posts the completion and shows the Inactive badge', async () => {
    const { api, dialog } = await openComplete(() => {
      api.set(employeeDetailOf({ lifecycleStatus: 'Inactive', endDate: '2026-12-21' }))
      return { status: 200 }
    })

    confirm(dialog)

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(offboardingCalls(api, '/offboarding/complete')).toHaveLength(1)
    await waitFor(() => expect(screen.getByText('Inactive')).toBeTruthy())
    expect(screen.queryByRole('button', { name: 'Complete offboarding' })).toBeNull()
  })

  it('closes the dialog on a 409 and keeps the message beside the actions after the status moved on', async () => {
    const message = 'The employee cannot complete offboarding from its current status.'
    const { api, dialog } = await openComplete(() => {
      api.set(employeeDetailOf({ lifecycleStatus: 'Inactive' }))
      return conflict(message)
    })

    confirm(dialog)

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    await waitFor(() => expect(screen.getByText('Inactive')).toBeTruthy())
    expect(screen.getByRole('alert').textContent).toBe(message)
    expect(screen.queryByRole('button', { name: /offboarding/ })).toBeNull()
  })

  it('AC-21.8 AC-22.10 shows the confirm button as a danger action', async () => {
    const { dialog } = await openComplete(() => ({ status: 200, body: {} }))

    expect(within(dialog).getByRole('button', { name: 'Confirm completion' }).className).toContain('text-danger')
  })

  it('shows a 404 as the generic message and re-enables the buttons', async () => {
    const { dialog } = await openComplete(() => ({ status: 404, body: { title: 'Not Found' } }))

    confirm(dialog)

    expect((await within(dialog).findByRole('alert')).textContent).toBe('The action failed. Please try again.')
    expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Confirm completion' }).disabled).toBe(false)
  })

  it('shows a failed request as the generic message and re-enables the buttons', async () => {
    const { dialog } = await openComplete(() => ({ status: 500, body: { title: 'Boom' } }))

    confirm(dialog)

    expect((await within(dialog).findByRole('alert')).textContent).toBe('The action failed. Please try again.')
    expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Confirm completion' }).disabled).toBe(false)
    expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(false)
  })

  it('stays open with disabled buttons while pending and posts once on a double click', async () => {
    const { api, dialog } = await openComplete()
    const release = holdPosts()

    confirm(dialog)
    await waitFor(() => expect(within(dialog).getByRole('button', { name: 'Completing…' })).toBeTruthy())
    fireEvent.click(within(dialog).getByRole('button', { name: 'Completing…' }))

    expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Completing…' }).disabled).toBe(true)
    expect(within(dialog).getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(true)
    release()
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(offboardingCalls(api, '/offboarding/complete')).toHaveLength(1)
  })

  it('closes on Cancel without calling the server', async () => {
    const { api, dialog } = await openComplete()

    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(offboardingCalls(api, '/offboarding/complete')).toHaveLength(0)
  })
})
