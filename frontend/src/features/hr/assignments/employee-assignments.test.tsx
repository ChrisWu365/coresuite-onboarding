import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'
import { sensitiveReply } from '@/test/sensitive'
import { depot } from '@/test/sites'
import type { Assignment } from '@/features/hr/assignments/assignments-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const base = { employeeId: detailId, endDate: null, isActive: true }
const active: Assignment = { ...base, id: 'a-1', siteId: depot.id, siteName: 'Auckland Depot', roleAtSite: 'Chef', startDate: '2026-12-07' }
const ended: Assignment = {
  ...base,
  id: 'a-2',
  siteId: 'site-2',
  siteName: 'Quay Kitchen',
  roleAtSite: '',
  startDate: '2026-11-01',
  endDate: '2026-11-30',
  isActive: false,
}

/** Serves the employee detail from mutable assignments; POSTs record the call and apply `after`. */
function serve(initial: Assignment[], after?: () => Assignment[]) {
  let assignments = initial
  const posts: { path: string; body: unknown }[] = []
  mockApi((method, url, body) => {
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    if (method === 'POST') {
      posts.push({ path: url.pathname, body })
      if (after) assignments = after()
      return { status: 200, body: {} }
    }
    if (url.pathname === '/api/admin/sites') return { status: 200, body: [depot] }
    // The page's contracts and H&S cards (and its outstanding alert) read lists.
    if (/\/(contracts|hs-acknowledgements)$/.test(url.pathname)) return { status: 200, body: [] }
    return { status: 200, body: employeeDetailOf({ assignments }) }
  })
  return { posts }
}

async function open() {
  renderApp(`/app/employees/${detailId}`)
  return within(await screen.findByRole('region', { name: 'Site assignments' }))
}

describe('employee site assignments', () => {
  it('lists the assignments in the API order with role, dates and status; only active rows can be ended', async () => {
    serve([active, ended])
    const section = await open()

    const first = within(section.getByRole('row', { name: /Auckland Depot/ }))
    expect(first.getByText('Chef')).toBeTruthy()
    expect(first.getByText('7 Dec 2026')).toBeTruthy()
    expect(first.getByText('Active').className).toContain('bg-success-soft')
    expect(first.getByRole('button', { name: 'End assignment at Auckland Depot' })).toBeTruthy()
    const second = within(section.getByRole('row', { name: /Quay Kitchen/ }))
    expect(second.getByText('Ended')).toBeTruthy()
    expect(second.getByText('30 Nov 2026')).toBeTruthy()
    // An empty role shows a dash (the end date of the active row also does).
    expect(second.getAllByText('—')).toHaveLength(1)
    expect(second.queryByRole('button')).toBeNull()
    expect(section.getAllByRole('row').map((row) => row.textContent?.slice(0, 8))).toEqual(['SiteRole', 'Auckland', 'Quay Kit'])
    expect(section.getByRole('link', { name: 'Auckland Depot' }).getAttribute('href')).toBe(`/app/sites/${depot.id}`)
  })

  it('AC-27.2 shows "Ends <date>" and keeps End for an active assignment with a scheduled end only', async () => {
    serve([{ ...active, endDate: '2026-12-22' }, { ...ended, siteName: 'Quay Kitchen' }])
    const section = await open()

    const first = within(section.getByRole('row', { name: /Auckland Depot/ }))
    expect(first.getByText('Ends 22 Dec 2026')).toBeTruthy()
    expect(first.getByText('Active')).toBeTruthy()
    expect(first.getByRole('button', { name: 'End assignment at Auckland Depot' })).toBeTruthy()
    expect(within(section.getByRole('row', { name: /Quay Kitchen/ })).queryByText(/^Ends /)).toBeNull()
  })

  it('shows no "Ends" text for an active assignment without an end date', async () => {
    serve([active])
    const section = await open()

    expect(section.queryByText(/^Ends /)).toBeNull()
  })

  it('says so when the employee has no assignment', async () => {
    serve([])
    const section = await open()
    expect(section.getByText('Not assigned to any site yet.')).toBeTruthy()
  })

  it('assigns a site and shows the new assignment after the refresh', async () => {
    const { posts } = serve([], () => [active])
    const section = await open()

    fireEvent.click(section.getByRole('button', { name: 'Assign to a site' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Assign to a site' }))
    await dialog.findByRole('option', { name: 'Auckland Depot' })
    fireEvent.change(dialog.getByLabelText('Site'), { target: { value: depot.id } })
    fireEvent.change(dialog.getByLabelText('Start date'), { target: { value: '2026-12-07' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Assign' }))

    expect(await section.findByRole('row', { name: /Auckland Depot/ })).toBeTruthy()
    expect(posts[0]?.path).toBe(`/api/admin/employees/${detailId}/sites`)
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  it('ends an active assignment and shows it as ended after the refresh', async () => {
    const { posts } = serve([active], () => [{ ...active, isActive: false, endDate: '2026-12-20' }])
    const section = await open()

    fireEvent.click(section.getByRole('button', { name: 'End assignment at Auckland Depot' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'End assignment' }))
    fireEvent.change(dialog.getByLabelText('End date'), { target: { value: '2026-12-20' } })
    fireEvent.click(dialog.getByRole('button', { name: 'End assignment' }))

    expect(await section.findByText('Ended')).toBeTruthy()
    const row = within(section.getByRole('row', { name: /Auckland Depot/ }))
    expect(row.queryByRole('button')).toBeNull()
    expect(posts[0]).toEqual({
      path: `/api/admin/employees/${detailId}/sites/a-1/end`,
      body: { endDate: '2026-12-20' },
    })
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })
})

describe('who may assign from the employee page', () => {
  it('AC-48.10 offers no assignment without sites.read', async () => {
    signInAs('Admin', permissionsOf.Admin.filter((key) => key !== 'sites.read'))
    serve([ended])
    const section = await open()

    expect(section.getByRole('row', { name: /Quay Kitchen/ })).toBeTruthy()
    expect(section.queryByRole('button', { name: 'Assign to a site' })).toBeNull()
  })

  it('AC-31.21 keeps the dialog and its message when the permission was lost and the button goes', async () => {
    mockApi((method, url, body) => {
      const sensitive = sensitiveReply(method, url, body)
      if (sensitive) return sensitive
      if (method === 'POST') {
        signInAs('Admin', permissionsOf.Admin.filter((key) => key !== 'employees.manage'))
        return { status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } }
      }
      if (url.pathname === '/api/admin/sites') return { status: 200, body: [depot] }
      if (/\/(contracts|hs-acknowledgements)$/.test(url.pathname)) return { status: 200, body: [] }
      return { status: 200, body: employeeDetailOf({ assignments: [] }) }
    })
    const section = await open()
    fireEvent.click(section.getByRole('button', { name: 'Assign to a site' }))
    const dialog = within(await screen.findByRole('dialog'))
    await dialog.findByRole('option', { name: depot.name })
    fireEvent.change(dialog.getByLabelText('Site'), { target: { value: depot.id } })
    fireEvent.change(dialog.getByLabelText('Start date'), { target: { value: '2027-01-04' } })

    fireEvent.click(dialog.getByRole('button', { name: 'Assign' }))

    await waitFor(() => expect(screen.queryByRole('button', { name: 'Assign to a site', hidden: true })).toBeNull())
    expect(dialog.getByRole('alert').textContent).toMatch(/permission/i)
    expect(screen.getByRole('dialog')).toBeTruthy()
  })
})
