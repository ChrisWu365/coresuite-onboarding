import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { openEmployee as open } from '@/test/employee-page'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const entry = (n: number) => ({ action: 'ProfileUpdated', fromStatus: null, toStatus: null, reason: null, actor: 'admin', occurredAt: `2026-12-0${n}T00:00:00Z` })

describe('employee history', () => {
  it('AC-22.9 shows the latest three events and "Show all <n> events" reveals the rest, then "Show fewer"', async () => {
    await open({ history: [entry(1), entry(2), entry(3), entry(4), entry(5)] })

    const list = () => within(screen.getByRole('list', { name: 'History' })).getAllByRole('listitem')
    expect(list()).toHaveLength(3)
    // The latest events: the last three of the oldest-first list.
    expect(list()[0]!.textContent).toContain('3 Dec 2026')
    expect(list()[2]!.textContent).toContain('5 Dec 2026')

    fireEvent.click(screen.getByRole('button', { name: 'Show all 5 events' }))
    expect(list()).toHaveLength(5)

    fireEvent.click(screen.getByRole('button', { name: 'Show fewer' }))
    await waitFor(() => expect(list()).toHaveLength(3))
  })

  it('AC-22.9 shows no button for three events or fewer', async () => {
    await open({ history: [entry(1), entry(2), entry(3)] })

    expect(within(screen.getByRole('list', { name: 'History' })).getAllByRole('listitem')).toHaveLength(3)
    expect(screen.queryByRole('button', { name: /^Show all \d+ events$/ })).toBeNull()
  })
})

describe('employee history labels', () => {
  it.each([
    ['OffboardingStarted', '2026-12-23', 'Offboarding startedLast day 23 Dec 2026'],
    ['OffboardingStarted', 'soon', 'Offboarding startedsoon'],
    ['OffboardingCompleted', null, 'Offboarding completed'],
    ['EmployeeActivated', null, 'Activated as an employee'],
    ['HsAssigned', null, 'H&S document assigned'],
    ['HsAcknowledged', null, 'H&S document acknowledged'],
    ['HsLinkRegenerated', null, 'New H&S link made'],
    ['HsLinkEmailQueued', null, 'H&S link email queued'],
    ['HsLinkEmailRetried', null, 'H&S link email retried'],
    ['HsLinkEmailCancelled', null, 'H&S link email cancelled'],
  ])('words %s with detail %s', async (action, reason, shown) => {
    await open({ history: [{ ...entry(1), action, reason }] })

    expect(within(screen.getByRole('list', { name: 'History' })).getByRole('listitem').textContent).toContain(shown)
  })
})

describe('edit profile sections', () => {
  it('AC-22.11 groups the ten fields in three titled sections and marks the optional ones', async () => {
    await open()
    fireEvent.click(screen.getByRole('button', { name: 'Edit profile' }))
    const sheet = within(await screen.findByRole('dialog', { name: 'Edit profile' }))

    const labels = (group: string) =>
      within(sheet.getByRole('group', { name: group }))
        .getAllByRole('textbox')
        .concat(within(sheet.getByRole('group', { name: group })).queryAllByLabelText(/date/i))
        .map((input) => (input as HTMLInputElement).labels?.[0]?.textContent)
    expect(new Set(labels('Employment'))).toEqual(new Set(['Full name', 'Email', 'Position title', 'Start date (optional)']))
    expect(new Set(labels('Personal details'))).toEqual(new Set(['Date of birth (optional)', 'Phone (optional)', 'Address (optional)']))
    expect(new Set(labels('Emergency contact'))).toEqual(new Set(['Name (optional)', 'Phone (optional)', 'Relationship (optional)']))
    // Required fields carry no marker.
    expect(sheet.getByLabelText('Full name')).toBeTruthy()
    expect(sheet.getByLabelText('Email')).toBeTruthy()
    expect(sheet.getByLabelText('Position title')).toBeTruthy()
  })
})
