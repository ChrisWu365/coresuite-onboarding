import { fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { nzToday } from '@/features/hr/shared/nz-today'
import { bar, dialog, openAction, press, result, serveBulk } from '@/test/bulk-actions'
import { renderApp } from '@/test/render-app'
import { depot } from '@/test/sites'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const open = async (server = serveBulk()) => {
  renderApp('/app/employees')
  await openAction('Assign to a site')
  return server
}
const siteSelect = () => dialog().findByRole<HTMLSelectElement>('combobox', { name: 'Site' })
async function check() {
  await waitFor(async () => expect((await siteSelect()).options.length).toBeGreaterThan(1))
  fireEvent.change(await siteSelect(), { target: { value: depot.id } })
  press('Check')
}
const assign = () => dialog().findByRole('button', { name: /^Assign \d/ })

describe('assigning many people to a site', () => {
  it('AC-53.14 offers active sites and today in New Zealand', async () => {
    await open()

    await waitFor(async () => expect((await siteSelect()).options).toHaveLength(2))
    expect(dialog().getByLabelText<HTMLInputElement>('Start date').value).toBe(nzToday())
    expect(dialog().getByText('For 3 people. Nothing is saved before you have seen the check.')).toBeTruthy()
  })

  it('AC-53.14 asks for a site', async () => {
    const server = await open()
    await siteSelect()

    press('Check')
    expect((await dialog().findByRole('alert')).textContent).toBe('Choose a site.')
    expect(server.posts).toHaveLength(0)
  })

  it('AC-53.7 checks without saving, names who is left out and why, and the button names the number', async () => {
    const server = serveBulk()
    server.post = () => ({
      status: 200,
      body: result(1, [['Ana', 'AlreadyAssigned'], ['Bo', 'StartsLater'], ['Cy', 'HasLeft'], [null, 'NotFound']], 0),
    })
    await open(server)
    await check()

    expect(await dialog().findByText(`1 person will be assigned to ${depot.name}.`)).toBeTruthy()
    expect(dialog().getByText('Nobody is emailed.')).toBeTruthy()
    for (const text of ['4 people are left out', 'Already at this site', 'Their own start date is later', 'Has left', 'Unknown person', 'Not found']) {
      expect(dialog().getByText(text)).toBeTruthy()
    }
    expect(dialog().getByRole('button', { name: 'Assign 1 person' })).toBeTruthy()
    expect(server.posts).toEqual([
      { path: '/api/admin/employees/bulk/site', body: { employeeIds: server.employees.map((e) => e.id), siteId: depot.id, roleAtSite: null, startDate: nzToday(), validateOnly: true } },
    ])
  })

  it('AC-53.7 has no confirm button when nobody is left', async () => {
    const server = serveBulk()
    server.post = () => ({ status: 200, body: result(0, [['Ana', 'AlreadyAssigned']]) })
    await open(server)
    await check()

    expect(await dialog().findByText('There is nobody to do this for.')).toBeTruthy()
    expect(dialog().getByText('Nothing will be changed.')).toBeTruthy()
    expect(dialog().queryByRole('button', { name: /^Assign/ })).toBeNull()
  })

  it('AC-53.8 AC-53.9 AC-53.13 shows what really happened, reloads the list and keeps the selection', async () => {
    const server = serveBulk()
    server.post = ({ body }) => ({ status: 200, body: body.validateOnly ? result(3) : result(2, [['Cy', 'HasLeft']], 0) })
    await open(server)
    await check()
    const before = server.gets.filter((path) => path.startsWith('/api/admin/employees?')).length
    fireEvent.click(await assign())

    expect(await dialog().findByText(`2 people assigned to ${depot.name}.`)).toBeTruthy()
    expect(dialog().getByText('1 person is unchanged')).toBeTruthy()
    expect(dialog().getByText('Cy')).toBeTruthy()
    expect(document.activeElement?.closest('[role="dialog"]')).not.toBeNull()
    await waitFor(() => expect(server.gets.filter((path) => path.startsWith('/api/admin/employees?')).length).toBeGreaterThan(before))
    press('Done')
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(bar().getByRole('status').textContent).toBe('3 people selected')
    await waitFor(() => expect(document.activeElement).toBe(bar().getByRole('button', { name: 'Assign to a site' })))
  })

  it('AC-53.11 sends one request for a double click and blocks closing while saving', async () => {
    const server = await open()
    await check()
    const button = await assign()

    fireEvent.click(button)
    fireEvent.click(button)
    expect(dialog().getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(true)
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    expect(screen.getByRole('dialog')).toBeTruthy()
    await dialog().findByRole('button', { name: 'Done' })
    expect(server.posts.filter((p) => !p.body.validateOnly)).toHaveLength(1)
  })

  it('AC-53.12 says the result is unknown after a lost connection and checks again', async () => {
    const server = serveBulk()
    server.post = ({ body }) => (body.validateOnly ? { status: 200, body: result(3) } : 'offline')
    await open(server)
    await check()
    fireEvent.click(await assign())

    expect(await dialog().findByText('We could not confirm the result')).toBeTruthy()
    press('Check again')
    expect(await assign()).toBeTruthy()
    expect(server.posts.map((p) => p.body.validateOnly)).toEqual([true, false, true])
  })

  it('AC-53.7 a check without a connection is an ordinary failure that can be tried again', async () => {
    const server = serveBulk()
    server.post = () => 'offline'
    await open(server)
    await check()

    expect(await dialog().findByText('This did not work')).toBeTruthy()
    expect(dialog().queryByText('We could not confirm the result')).toBeNull()
    server.post = () => ({ status: 200, body: result(3) })
    press('Try again')
    expect(await assign()).toBeTruthy()
  })

  it.each([
    [409, { title: 'Conflict', errors: { status: ['The site is not active.'] } }, 'The site is not active.'],
    [404, { title: 'Not Found' }, 'The site was not found.'],
  ])('AC-53.14 goes back to the form on %i with refreshed choices', async (status, body, message) => {
    const server = serveBulk()
    server.post = () => ({ status, body })
    await open(server)
    await check()

    expect((await dialog().findByRole('alert')).textContent).toContain(message)
    expect(await siteSelect()).toBeTruthy()
    await waitFor(() => expect(server.gets.filter((path) => path.startsWith('/api/admin/sites')).length).toBeGreaterThan(1))
  })

  it('AC-53.10 says in the dialog that the permission is gone', async () => {
    const server = serveBulk()
    server.post = () => ({ status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } })
    await open(server)
    await check()

    expect((await dialog().findByRole('alert')).textContent).toContain('You do not have permission to do this.')
  })

  it('AC-53.14 covers loading, failed and empty sites', async () => {
    const server = serveBulk()
    server.sitesReply = { status: 500 }
    await open(server)

    expect((await dialog().findByRole('alert')).textContent).toBe('Could not load the sites.')
    server.sitesReply = { status: 200, body: [] }
    press('Retry')
    expect(await dialog().findByText('No active sites. Create or reactivate a site first.')).toBeTruthy()
    expect(dialog().queryByRole('button', { name: 'Check' })).toBeNull()
  })

  it('AC-48.14 asks before typed input is discarded', async () => {
    await open()
    await siteSelect()

    fireEvent.change(dialog().getByLabelText('Role at site (optional)'), { target: { value: 'Packer' } })
    press('Cancel')
    expect(await screen.findByRole('button', { name: 'Keep editing' })).toBeTruthy()
  })
})
