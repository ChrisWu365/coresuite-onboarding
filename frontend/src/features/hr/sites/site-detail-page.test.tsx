import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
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
    if (url.pathname === '/api/admin/employees') return { status: 200, body: [noor, omar] }
    return { status: 200, body: [site] }
  })
  return { posts }
}

async function open(site = depot) {
  renderApp(`/sites/${site.id}`)
  await screen.findByRole('heading', { name: site.name })
  return within(await screen.findByRole('region', { name: 'Assignments' }))
}

describe('site detail page', () => {
  it('shows the summary and the assignments in the API order', async () => {
    serveSite()
    const section = await open()

    expect(screen.getByText('1 Queen Street, Auckland')).toBeTruthy()
    expect(screen.getAllByText('Active')[0]!.className).toContain('bg-emerald-50')
    const first = within(await section.findByRole('row', { name: /Noor Khan/ }))
    expect(first.getByText('Chef')).toBeTruthy()
    expect(first.getByText('Sous chef')).toBeTruthy()
    expect(first.getByText('7 Dec 2026')).toBeTruthy()
    expect(first.getByText('Active').className).toContain('bg-emerald-50')
    expect(first.getByRole('link', { name: 'Noor Khan' }).getAttribute('href')).toBe(`/employees/${noor.id}`)
    const second = within(section.getByRole('row', { name: /Omar Said/ }))
    expect(second.getByText('Ended')).toBeTruthy()
    expect(second.getByText('30 Nov 2026')).toBeTruthy()
    expect(second.getAllByText('—')).toHaveLength(1)
    expect(second.queryByRole('button')).toBeNull()
    expect(section.getAllByRole('row').map((row) => row.textContent?.slice(0, 4))).toEqual(['Empl', 'Noor', 'Omar'])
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
    expect(screen.getByText('Inactive').className).toContain('bg-rose-50')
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
    renderApp(`/sites/${depot.id}`)

    fireEvent.click(await screen.findByRole('button', { name: 'Edit site' }))
    const sheet = within(await screen.findByRole('dialog', { name: 'Edit site' }))
    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'Quay Kitchen' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Save changes' }))

    expect(await screen.findByRole('heading', { name: 'Quay Kitchen' })).toBeTruthy()
  })
})

describe('site detail states', () => {
  it('shows a loading message first', async () => {
    mockApi(() => ({ status: 200, body: depot }))
    renderApp(`/sites/${depot.id}`)
    expect(await screen.findByText('Loading…')).toBeTruthy()
  })

  it('says "Site not found" for an unknown site without retrying', async () => {
    let requests = 0
    mockApi((_method, url) => {
      if (url.pathname.startsWith('/api/admin/sites/')) requests += 1
      return { status: 404, body: { status: 404, title: 'Not Found' } }
    })
    renderApp(`/sites/${depot.id}`)

    expect((await screen.findByRole('alert')).textContent).toBe('Site not found')
    expect(requests).toBe(1)
  })

  it('reports a failed load', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Server error' } }))
    renderApp(`/sites/${depot.id}`)

    const alert = await screen.findByRole('alert', {}, { timeout: 10_000 })
    expect(alert.textContent).toBe('Could not load the site. Reload the page to try again.')
  }, 15_000)

  it('reports failed assignments while the summary still shows', async () => {
    mockApi((_method, url) =>
      url.pathname.endsWith('/assignments')
        ? { status: 500, body: { title: 'Server error' } }
        : { status: 200, body: depot },
    )
    renderApp(`/sites/${depot.id}`)

    await screen.findByRole('heading', { name: 'Auckland Depot' })
    const alert = await screen.findByText('Could not load the assignments. Reload the page to try again.', {}, { timeout: 10_000 })
    expect(alert).toBeTruthy()
  }, 15_000)
})

describe('site detail retry', () => {
  it('retries a failed assignments load and then lists the assignments', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname.endsWith('/assignments')) {
        return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: [active] }
      }
      return { status: 200, body: depot }
    })
    renderApp(`/sites/${depot.id}`)

    await screen.findByText('Could not load the assignments. Reload the page to try again.', {}, { timeout: 10_000 })
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('row', { name: /Noor Khan/ })).toBeTruthy()
  }, 15_000)

  it('retries a failed site load and then shows the site', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname.endsWith('/assignments')) return { status: 200, body: [] }
      return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: depot }
    })
    renderApp(`/sites/${depot.id}`)

    await screen.findByText('Could not load the site. Reload the page to try again.', {}, { timeout: 10_000 })
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('heading', { name: 'Auckland Depot' })).toBeTruthy()
  }, 15_000)
})

describe('sites list navigation', () => {
  it('opens the site page from the name link', async () => {
    serve([depot])
    const router = renderApp('/sites')

    fireEvent.click(await screen.findByRole('link', { name: 'Auckland Depot' }))

    await waitFor(() => expect(router.state.location.pathname).toBe(`/sites/${depot.id}`))
  })
})
