import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { asRole, resetScene, requests, scene, serve } from '@/test/company-access'
import { renderApp } from '@/test/render-app'
import { loadHome } from './page-load'

vi.mock('@/auth/userManager')
vi.mock('./page-load')

beforeEach(resetScene)

afterEach(() => {
  setActiveTenant(null)
  vi.clearAllMocks()
})

const leaveCalls = () => requests().filter((request) => request.url.endsWith('/api/admin/members/leave'))

async function openLeave() {
  fireEvent.click(await screen.findByRole('button', { name: 'Leave company' }))
  return within(await screen.findByRole('dialog', { name: 'Leave Alpha Ltd?' }))
}

describe('Leave company in the sidebar panel', () => {
  it.each(['Owner', 'Admin', 'Member'] as const)('AC-33.19 is offered to %s', async (role) => {
    scene.tenants = [asRole(role)]
    serve()
    renderApp('/sites')

    expect(await within(await screen.findByRole('complementary')).findByRole('button', { name: 'Leave company' })).toBeTruthy()
  })

  it('AC-33.19 is offered in the icon rail too', async () => {
    localStorage.setItem('coresuite.sidebar-collapsed', 'true')
    serve()
    renderApp('/sites')

    expect(await screen.findByRole('button', { name: 'Leave company' })).toBeTruthy()
  })

  it('AC-33.19 asks first, in a danger dialog, and sends nothing until confirmed', async () => {
    serve()
    renderApp('/sites')
    const dialog = await openLeave()

    expect(dialog.getByText(/You will no longer be able to open it\./)).toBeTruthy()
    expect(dialog.getByRole('button', { name: 'Leave company' }).getAttribute('data-variant')).toBe('danger')
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())

    expect(leaveCalls()).toEqual([])
    expect(loadHome).not.toHaveBeenCalled()
  })

  it('AC-33.19 leaves with a POST and then loads the home page afresh', async () => {
    scene.tenants = [asRole('Member')]
    serve()
    scene.other = (path) => (path === '/api/admin/members/leave' ? { status: 204 } : { status: 200, body: [] })
    renderApp('/sites')
    const dialog = await openLeave()

    fireEvent.click(dialog.getByRole('button', { name: 'Leave company' }))

    await waitFor(() => expect(loadHome).toHaveBeenCalledOnce())
    expect(leaveCalls().map((request) => request.method)).toEqual(['POST'])
    expect(dialog.getByRole('button', { name: 'Leaving…' })).toHaveProperty('disabled', true)
  })

  it('AC-33.17 shows a 409 last_owner in the dialog and does not reload', async () => {
    const message = 'A company must keep at least one Owner.'
    serve()
    scene.other = (path) => (path === '/api/admin/members/leave' ? { status: 409, body: { title: 'Conflict', status: 409, errors: { status: [message] } } } : { status: 200, body: [] })
    renderApp('/sites')
    const dialog = await openLeave()

    fireEvent.click(dialog.getByRole('button', { name: 'Leave company' }))

    expect((await dialog.findByRole('alert')).textContent).toBe(message)
    expect(dialog.getByRole('button', { name: 'Leave company' })).toHaveProperty('disabled', false)
    expect(loadHome).not.toHaveBeenCalled()
  })
})
