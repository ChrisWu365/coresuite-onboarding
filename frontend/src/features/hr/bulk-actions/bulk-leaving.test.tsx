import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { bar, dialog, openAction, press, serveBulk } from '@/test/bulk-actions'
import { people, type } from '@/test/employee-list'
import { holdRequests } from '@/test/paged'
import { renderApp } from '@/test/render-app'
import { renderInBrowser } from '@/test/render-in-browser'
import { signInAs } from '@/test/roles'
import { depot } from '@/test/sites'

vi.mock('@/auth/userManager')

let history: { destroy: () => void } | undefined
afterEach(() => history?.destroy())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const rowBox = (name: string) => screen.getByRole<HTMLInputElement>('checkbox', { name: `Select ${name}` })
const headerBox = () => screen.getByRole('checkbox', { name: 'Select everyone on this page' })

describe('leaving a bulk dialog', () => {
  it.each([
    ['Assign to a site', 'Assign 3 people'],
    ['Assign H&S documents', 'Assign to 3 people'],
    ['Email H&S links', 'Email 3 people'],
  ])('AC-53.11 asks before browser Back leaves "%s" while it saves', async (action, confirm) => {
    serveBulk()
    const router = renderInBrowser('/app')
    history = router.history
    await screen.findByRole('navigation', { name: 'Main' })
    await act(() => router.navigate({ to: '/app/employees' }))
    await openAction(action)
    if (action === 'Assign to a site') {
      await waitFor(() => expect(dialog().getByRole<HTMLSelectElement>('combobox', { name: 'Site' }).options.length).toBeGreaterThan(1))
      fireEvent.change(dialog().getByRole('combobox', { name: 'Site' }), { target: { value: depot.id } })
      press('Check')
    }
    if (action === 'Assign H&S documents') {
      fireEvent.click(await dialog().findByRole('checkbox', { name: /Site safety rules/ }))
      press('Check')
    }
    const button = await dialog().findByRole('button', { name: confirm })
    const release = holdRequests()
    fireEvent.click(button)
    act(() => window.history.back())

    expect(await screen.findByRole('alertdialog', { name: 'This is still being saved' })).toBeTruthy()
    expect(router.state.location.pathname).toBe('/app/employees')
    await act(() => Promise.resolve(release()))
    await waitFor(() => expect(screen.queryByRole('alertdialog')).toBeNull())
    expect(router.state.location.pathname).toBe('/app/employees')
    expect(await dialog().findByRole('button', { name: 'Done' })).toBeTruthy()
  })

  it('AC-53.10 moves the focus to the list when the button that opened the dialog is gone', async () => {
    const server = serveBulk()
    server.post = () => {
      signInAs('Member', ['employees.read'])
      return { status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } }
    }
    renderApp('/app/employees')
    await openAction('Email H&S links')
    await waitFor(() => expect(screen.queryByRole('checkbox', { hidden: true })).toBeNull())

    press('Cancel')
    await waitFor(() => expect(document.activeElement?.contains(screen.getByLabelText('Search employees'))).toBe(true))
    expect(document.activeElement).not.toBe(document.body)
  })
})

describe('selecting all after something changed', () => {
  it('AC-53.5 drops the failure of one list when another is shown', async () => {
    const server = serveBulk(people(60))
    server.idsReply = { status: 500 }
    renderApp('/app/employees')
    await screen.findByText('Person 001')
    fireEvent.click(headerBox())
    fireEvent.click(bar().getByRole('button', { name: 'Select all 60 in this list' }))
    await bar().findByRole('alert')

    type('Person 0')
    await waitFor(() => expect(bar().queryByRole('alert')).toBeNull())
    expect(bar().queryByRole('button', { name: 'Retry' })).toBeNull()
  })

  it('AC-53.5 offers the list again when somebody of it was unticked, whoever else is selected', async () => {
    const server = serveBulk(people(60))
    server.idsReply = { status: 200, body: { ids: people(55).map((person) => person.id), totalCount: 60 } }
    renderApp('/app/employees')
    await screen.findByText('Person 001')
    fireEvent.click(screen.getByRole('button', { name: 'Next' }))
    await screen.findByText('Person 056')
    for (const n of [56, 57, 58, 59, 60]) fireEvent.click(rowBox(`Person 0${n}`))
    fireEvent.click(screen.getByRole('button', { name: 'Previous' }))
    await screen.findByText('Person 001')
    fireEvent.click(headerBox())
    fireEvent.click(bar().getByRole('button', { name: 'Select all 60 in this list' }))
    await waitFor(() => expect(bar().getByRole('status').textContent).toContain('60 people selected'))

    fireEvent.click(screen.getByRole('button', { name: 'Next' }))
    await screen.findByText('Person 051')
    fireEvent.click(rowBox('Person 051'))
    fireEvent.click(screen.getByRole('button', { name: 'Previous' }))
    await screen.findByText('Person 001')
    expect(await bar().findByRole('button', { name: 'Select all 60 in this list' })).toBeTruthy()
  })
})
