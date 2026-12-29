import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { bar, headerBox, region, rowBox, serveBulk } from '@/test/bulk-actions'
import { people, type } from '@/test/employee-list'
import { holdRequests } from '@/test/paged'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const shown = () => screen.findByText('Person 001')
const count = () => bar().getByRole('status').textContent

describe('selecting employees', () => {
  it('AC-53.1 has a named checkbox per row and a header checkbox that is partly ticked', async () => {
    serveBulk()
    renderApp('/app/employees')
    await shown()

    fireEvent.click(rowBox('Person 002'))
    expect(rowBox('Person 002').checked).toBe(true)
    expect(headerBox().indeterminate).toBe(true)
    fireEvent.click(headerBox())
    expect(headerBox().checked).toBe(true)
    expect(headerBox().indeterminate).toBe(false)
    expect(count()).toBe('3 people selected')
    fireEvent.click(headerBox())
    expect(region()).toBeNull()
  })

  it('AC-53.1 AC-53.10 has no checkboxes without a permission for any action', async () => {
    signInAs('Member')
    serveBulk()
    renderApp('/app/employees')
    await shown()

    expect(screen.queryByRole('checkbox')).toBeNull()
  })

  it.each([
    [['employees.read', 'sites.read', 'employees.manage'] as const, ['Assign to a site']],
    [['employees.read', 'employees.manage'] as const, []],
    [['employees.read', 'hs.read', 'hs.manage'] as const, ['Assign H&S documents', 'Email H&S links']],
  ])('AC-53.10 with %j offers %j', async (permissions, actions) => {
    signInAs('Member', permissions)
    serveBulk()
    renderApp('/app/employees')
    await shown()

    if (actions.length === 0) {
      expect(screen.queryByRole('checkbox')).toBeNull()
      return
    }
    fireEvent.click(rowBox('Person 001'))
    const names = ['Assign to a site', 'Assign H&S documents', 'Email H&S links']
    expect(names.filter((name) => screen.queryByRole('button', { name }))).toEqual(actions)
  })

  it('AC-53.2 says how many are selected and Clear moves the focus to the header checkbox', async () => {
    serveBulk(people(60))
    renderApp('/app/employees')
    await shown()

    fireEvent.click(rowBox('Person 001'))
    expect(count()).toBe('1 person selected')
    fireEvent.click(screen.getByRole('button', { name: 'Next' }))
    await screen.findByText('Person 051')
    expect(count()).toBe('1 person selected, 1 of them not on this page')
    fireEvent.click(bar().getByRole('button', { name: 'Clear' }))
    expect(region()).toBeNull()
    expect(document.activeElement).toBe(headerBox())
  })

  it('AC-53.2 Clear while the list loads moves the focus to the list', async () => {
    serveBulk(people(60))
    renderApp('/app/employees')
    await shown()
    fireEvent.click(rowBox('Person 001'))

    const release = holdRequests()
    fireEvent.click(screen.getByRole('button', { name: 'Next' }))
    await waitFor(() => expect(headerBox().disabled).toBe(true))
    fireEvent.click(bar().getByRole('button', { name: 'Clear' }))
    expect(document.activeElement).not.toBe(document.body)
    expect(document.activeElement?.contains(headerBox())).toBe(true)
    release()
    await screen.findByText('Person 051')
  })

  it('AC-53.3 keeps the selection over a search and over opening an employee', async () => {
    serveBulk()
    const router = renderApp('/app/employees')
    await shown()
    fireEvent.click(rowBox('Person 001'))

    type('Person 002')
    await waitFor(() => expect(screen.queryByText('Person 001')).toBeNull())
    expect(count()).toBe('1 person selected, 1 of them not on this page')
    fireEvent.click(rowBox('Person 002'))
    fireEvent.click(screen.getByRole('link', { name: 'Person 002' }))
    await waitFor(() => expect(router.state.location.pathname).toContain('002'))
    act(() => router.history.back())
    await waitFor(() => expect(count()).toContain('2 people selected'))
  })

  it('AC-53.3 rows that are still loading cannot be ticked', async () => {
    serveBulk(people(60))
    renderApp('/app/employees')
    await shown()

    const release = holdRequests()
    fireEvent.click(screen.getByRole('button', { name: 'Next' }))
    await waitFor(() => expect(rowBox('Person 001').disabled).toBe(true))
    expect(headerBox().disabled).toBe(true)
    release()
    await screen.findByText('Person 051')
    expect(rowBox('Person 051').disabled).toBe(false)
  })

  it('AC-53.3 nobody can be ticked from typing a search until its answer is shown', async () => {
    serveBulk()
    renderApp('/app/employees')
    await shown()

    // In a browser the press on a box takes the focus out of the field, which sends the search and loses the click.
    type('Person 002')
    expect(headerBox().disabled).toBe(true)
    expect(rowBox('Person 001').disabled).toBe(true)
    const release = holdRequests()
    fireEvent.blur(screen.getByRole('searchbox', { name: 'Search employees' }))
    // The search is on its way: from here the rows are the previous ones.
    await waitFor(() => expect(vi.mocked(fetch).mock.calls.some(([input]) => String(input instanceof Request ? input.url : input).includes('search='))).toBe(true))
    expect(headerBox().disabled).toBe(true)
    release()
    await waitFor(() => expect(screen.queryByText('Person 001')).toBeNull())
    expect(headerBox().disabled).toBe(false)
    fireEvent.click(headerBox())
    expect(count()).toBe('1 person selected')
  })

  it('AC-53.4 a click in the tick cell does not open the employee, a click on the row does', async () => {
    serveBulk()
    const router = renderApp('/app/employees')
    await shown()

    const label = rowBox('Person 001').closest('label')!
    fireEvent.click(label)
    expect(rowBox('Person 001').checked).toBe(true)
    expect(router.state.location.pathname).toBe('/app/employees')
    fireEvent.click(screen.getByText('Person 001').closest('tr')!.querySelectorAll('td')[2]!)
    await waitFor(() => expect(router.state.location.pathname).toContain('001'))
  })

  it('AC-53.5 selects all of the list with the filters shown', async () => {
    const server = serveBulk(people(60))
    renderApp('/app/employees?sort=Name')
    await shown()

    fireEvent.click(headerBox())
    fireEvent.click(bar().getByRole('button', { name: 'Select all 60 in this list' }))
    await waitFor(() => expect(count()).toBe('60 people selected, 10 of them not on this page'))
    expect(server.gets).toContain('/api/admin/employees/ids?currentOnly=true&sort=Name')
    expect(screen.queryByRole('button', { name: /^Select all/ })).toBeNull()
  })

  it('AC-53.5 is off while the typed search is not sent yet', async () => {
    serveBulk(people(60))
    renderApp('/app/employees')
    await shown()
    fireEvent.click(headerBox())

    type('Person')
    expect(bar().getByRole<HTMLButtonElement>('button', { name: 'Select all 60 in this list' }).disabled).toBe(true)
  })

  it('AC-53.5 shows a failure in the bar and tries again', async () => {
    const server = serveBulk(people(60))
    server.idsReply = { status: 500 }
    renderApp('/app/employees')
    await shown()
    fireEvent.click(headerBox())

    fireEvent.click(bar().getByRole('button', { name: 'Select all 60 in this list' }))
    expect((await bar().findByRole('alert')).textContent).toContain('Could not select everyone. Nothing was added.')
    server.idsReply = undefined
    fireEvent.click(bar().getByRole('button', { name: 'Retry' }))
    await waitFor(() => expect(count()).toContain('60 people selected'))
    expect(bar().queryByRole('alert')).toBeNull()
  })

  it('AC-53.5 AC-53.6 offers up to 500 and then says that this is the most', async () => {
    serveBulk(people(600))
    renderApp('/app/employees')
    await shown()
    fireEvent.click(headerBox())

    fireEvent.click(bar().getByRole('button', { name: 'Select up to 500 of 600' }))
    await waitFor(() => expect(count()).toContain('500 people selected'))
    expect(bar().getByText('500 people are the most you can select at once.')).toBeTruthy()
  })
})
