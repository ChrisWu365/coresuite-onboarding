import { QueryClient } from '@tanstack/react-query'
import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { setupStatusKey } from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import { noor, omar } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'
import { depot, serve, yard } from '@/test/sites'
import type { SiteAssignment } from '@/features/hr/assignments/assignments-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const active: SiteAssignment = {
  id: 'a-1',
  employeeId: noor.id,
  employeeName: 'Noor Khan',
  positionTitle: 'Chef',
  roleAtSite: 'Sous chef',
  startDate: '2026-12-07',
  endDate: null,
  isActive: true,
}
const ended: SiteAssignment = {
  ...active,
  id: 'a-2',
  employeeId: omar.id,
  employeeName: 'Omar Said',
  positionTitle: 'Cleaner',
  roleAtSite: '',
  startDate: '2026-11-01',
  endDate: '2026-11-30',
  isActive: false,
}

type Post = { path: string; body: unknown }

/** Serves one site and its assignments from mutable state; POSTs are recorded and apply `after`. */
function serveSite(site = depot, initial: SiteAssignment[] = [active, ended], after?: () => SiteAssignment[]) {
  let assignments = initial
  const posts: Post[] = []
  mockApi((method, url, body) => {
    if (method === 'POST') {
      posts.push({ path: url.pathname, body })
      if (after) assignments = after()
      return { status: 200, body: {} }
    }
    if (url.pathname === `/api/admin/sites/${site.id}`) return { status: 200, body: site }
    if (url.pathname === `/api/admin/sites/${site.id}/assignments`) return { status: 200, body: assignments }
    // AC-52.12: the dialog asks for the choices; the paged list is not answered here.
    if (url.pathname === '/api/admin/employees/choices') return { status: 200, body: [noor, omar] }
    return { status: 200, body: [site] }
  })
  return { posts }
}

async function open(site = depot) {
  renderApp(`/app/sites/${site.id}`)
  await screen.findByRole('heading', { name: site.name })
  return within(await screen.findByRole('region', { name: 'Assignments' }))
}

describe('site detail page', () => {
  it('shows the summary and the assignments in the API order', async () => {
    serveSite()
    const section = await open()

    expect(screen.getByText('1 Queen Street, Auckland')).toBeTruthy()
    expect(screen.getAllByText('Active')[0]!.className).toContain('bg-success-soft')
    const first = within(await section.findByRole('row', { name: /Noor Khan/ }))
    expect(first.getByText('Chef')).toBeTruthy()
    expect(first.getByText('Sous chef')).toBeTruthy()
    expect(first.getByText('7 Dec 2026')).toBeTruthy()
    expect(first.getByText('Active').className).toContain('bg-success-soft')
    expect(first.getByRole('link', { name: 'Noor Khan' }).getAttribute('href')).toBe(`/app/employees/${noor.id}`)
    const second = within(section.getByRole('row', { name: /Omar Said/ }))
    expect(second.getByText('Ended')).toBeTruthy()
    expect(second.getByText('30 Nov 2026')).toBeTruthy()
    expect(second.getAllByText('—')).toHaveLength(1)
    expect(second.queryByRole('button')).toBeNull()
    expect(section.getAllByRole('row').map((row) => row.textContent?.slice(0, 4))).toEqual(['Empl', 'Noor', 'Omar'])
  })

  it('AC-24.15 counts the people assigned from the current assignments and shows "Ongoing" for an open end', async () => {
    serveSite()
    const section = await open()

    expect(await screen.findByText('1 active')).toBeTruthy()
    expect(screen.getByText('People assigned')).toBeTruthy()
    const first = within(await section.findByRole('row', { name: /Noor Khan/ }))
    expect(first.getByText('Ongoing')).toBeTruthy()
    expect(within(section.getByRole('row', { name: /Omar Said/ })).queryByText('Ongoing')).toBeNull()
  })

  it('AC-27.2 shows "Ends <date>" for an active assignment with a scheduled end and offers End again', async () => {
    serveSite(depot, [{ ...active, endDate: '2026-12-22' }, ended])
    const section = await open()

    const first = within(await section.findByRole('row', { name: /Noor Khan/ }))
    expect(first.getByText('Ends 22 Dec 2026')).toBeTruthy()
    expect(first.getByRole('button', { name: 'End assignment of Noor Khan' })).toBeTruthy()
    expect(within(section.getByRole('row', { name: /Omar Said/ })).queryByText(/^Ends /)).toBeNull()
  })

  it('AC-24.15 offers Assign employee in the Assignments card header as the primary action, and End on active rows only', async () => {
    serveSite()
    const section = await open()

    const assign = section.getByRole('button', { name: 'Assign employee' })
    expect(assign.getAttribute('data-variant')).toBe('primary')
    expect(assign.closest('[data-slot="card-header"]')).toBeTruthy()
    expect(await section.findByRole('button', { name: 'End assignment of Noor Khan' })).toBeTruthy()
    expect(section.getAllByRole('button', { name: /^End assignment of/ })).toHaveLength(1)
  })

  it('says so when nobody is assigned', async () => {
    serveSite(depot, [])
    const section = await open()
    expect(await section.findByText('Nobody has been assigned to this site yet.')).toBeTruthy()
  })

  it('shows an inactive site without an assign action', async () => {
    serveSite(yard, [ended])
    const section = await open(yard)

    expect(screen.getByText('Not provided')).toBeTruthy()
    expect(await screen.findByText('0 active')).toBeTruthy()
    expect(screen.getByText('Inactive').className).toContain('bg-neutral-soft')
    expect(section.queryByRole('button', { name: 'Assign employee' })).toBeNull()
    expect(await section.findByRole('row', { name: /Omar Said/ })).toBeTruthy()
  })

  it('assigns an employee chosen on the site page and shows the new row', async () => {
    const { posts } = serveSite(depot, [], () => [active])
    const section = await open()

    fireEvent.click(section.getByRole('button', { name: 'Assign employee' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Assign to a site' }))
    await dialog.findByRole('option', { name: 'Noor Khan' })
    expect(dialog.queryByLabelText('Site')).toBeNull()
    fireEvent.change(dialog.getByLabelText('Employee'), { target: { value: noor.id } })
    fireEvent.change(dialog.getByLabelText('Start date'), { target: { value: '2026-12-07' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Assign' }))

    expect(await section.findByRole('row', { name: /Noor Khan/ })).toBeTruthy()
    expect(posts[0]).toEqual({
      path: `/api/admin/employees/${noor.id}/sites`,
      body: { siteId: depot.id, roleAtSite: null, startDate: '2026-12-07' },
    })
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  it('ends an active assignment and shows it as ended', async () => {
    const { posts } = serveSite(depot, [active], () => [{ ...active, isActive: false, endDate: '2026-12-20' }])
    const section = await open()

    fireEvent.click(await section.findByRole('button', { name: 'End assignment of Noor Khan' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'End assignment' }))
    fireEvent.change(dialog.getByLabelText('End date'), { target: { value: '2026-12-20' } })
    fireEvent.click(dialog.getByRole('button', { name: 'End assignment' }))

    expect(await section.findByText('Ended')).toBeTruthy()
    expect(posts[0]).toEqual({ path: `/api/admin/employees/${noor.id}/sites/a-1/end`, body: { endDate: '2026-12-20' } })
    expect(section.queryByRole('button', { name: 'End assignment of Noor Khan' })).toBeNull()
  })

  it('edits the site through the form sheet and shows the new name', async () => {
    let site = depot
    mockApi((method, url) => {
      if (method === 'PUT') {
        site = { ...depot, name: 'Quay Kitchen' }
        return { status: 200, body: site }
      }
      return { status: 200, body: url.pathname.endsWith('/assignments') ? [] : site }
    })
    renderApp(`/app/sites/${depot.id}`)

    fireEvent.click(await screen.findByRole('button', { name: 'Edit site' }))
    const sheet = within(await screen.findByRole('dialog', { name: 'Edit site' }))
    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'Quay Kitchen' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Save changes' }))

    expect(await screen.findByRole('heading', { name: 'Quay Kitchen' })).toBeTruthy()
  })
})

describe('sites list navigation', () => {
  it('opens the site page from the name link', async () => {
    serve([depot])
    const router = renderApp('/app/sites')

    fireEvent.click(await screen.findByRole('link', { name: 'Auckland Depot' }))

    await waitFor(() => expect(router.state.location.pathname).toBe(`/app/sites/${depot.id}`))
  })
})

describe('AC-48.4 deactivating a site', () => {
  it('AC-48.4 has the set-up status read again', async () => {
    mockApi((method, url) => {
      if (method === 'POST') return { status: 200, body: { ...depot, isActive: false } }
      if (url.pathname === `/api/admin/sites/${depot.id}`) return { status: 200, body: depot }
      return { status: 200, body: [] }
    })
    renderApp(`/app/sites/${depot.id}`)
    fireEvent.click(await screen.findByRole('button', { name: 'Deactivate' }))
    const confirm = within(await screen.findByRole('dialog')).getByRole('button', { name: 'Deactivate' })
    await waitFor(() => expect(confirm).toHaveProperty('disabled', false))
    const invalidated = vi.spyOn(QueryClient.prototype, 'invalidateQueries')

    fireEvent.click(confirm)

    await waitFor(() => expect(invalidated).toHaveBeenCalledWith({ queryKey: setupStatusKey }))
    invalidated.mockRestore()
  })
})
