import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { listSites } from '@/api/sites-list-api'
import { getAccessToken } from '@/auth/userManager'
import { bar, headerBox, region, rowBox, serveBulk } from '@/test/bulk-actions'
import { people } from '@/test/employee-list'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

afterEach(() => setActiveTenant(null))

const settle = () => act(() => new Promise<void>((resolve) => setTimeout(resolve, 50)))

/** The server of the bulk tests with an access version, which the test can change, and a `select all` it can hold back. */
function serveVersions() {
  serveBulk(people(60))
  const answer = vi.mocked(fetch).getMockImplementation()!
  const server = { version: 'v1', heldIds: undefined as Promise<void> | undefined }
  vi.mocked(fetch).mockImplementation(async (input, init) => {
    const { pathname } = new URL((input as Request).url)
    const version = server.version
    if (pathname === '/api/admin/employees/ids') await server.heldIds
    const response = await answer(input, init)
    if (pathname !== '/api/admin/me') {
      const headers = new Headers(response.headers)
      headers.set('X-Access-Version', version)
      return new Response(await response.text(), { status: response.status, headers })
    }
    const me = (await response.json()) as { tenants: object[] }
    const tenants = me.tenants.map((tenant) => ({ ...tenant, accessVersion: server.version }))
    return new Response(JSON.stringify({ ...me, tenants }), { headers: response.headers })
  })
  return server
}

async function changeAccess(server: { version: string }) {
  server.version = 'v2'
  await act(async () => void (await listSites(false)))
  await settle()
}

async function openList() {
  renderApp('/app/employees')
  await screen.findByText('Person 001')
  await settle()
}

describe('AC-55.25 the selection when the access changes', () => {
  it('AC-55.25 ends the selection, and the next tick starts a new one', async () => {
    const server = serveVersions()
    await openList()
    for (const name of ['Person 001', 'Person 002', 'Person 003']) fireEvent.click(rowBox(name))

    await changeAccess(server)

    await waitFor(() => expect(region()).toBeNull())
    expect(rowBox('Person 001').checked).toBe(false)
    fireEvent.click(rowBox('Person 004'))
    expect(bar().getByRole('status').textContent).toBe('1 person selected')
    expect(rowBox('Person 004').checked).toBe(true)
  })

  it('AC-55.25 ignores a `select all` answer that was asked for before the change', async () => {
    const server = serveVersions()
    await openList()
    fireEvent.click(headerBox())
    let release = () => {}
    server.heldIds = new Promise<void>((resolve) => (release = resolve))
    fireEvent.click(bar().getByRole('button', { name: 'Select all 60 in this list' }))
    await changeAccess(server)
    await waitFor(() => expect(region()).toBeNull())

    release()
    await settle()

    expect(region()).toBeNull()
    fireEvent.click(rowBox('Person 004'))
    expect(bar().getByRole('status').textContent).toBe('1 person selected')
  })
})
