import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { asRole, meCalls, refused, resetScene, scene, serve } from '@/test/company-access'
import { renderApp } from '@/test/render-app'
import { inRole } from '@/test/roles'
import { detailId, detailOf } from '@/test/candidates'
import { detailId as employeeId, employeeDetailOf } from '@/test/employees'
import { depot } from '@/test/sites'
import { emptyBody } from '@/test/paged'

vi.mock('@/auth/userManager')

beforeEach(resetScene)

afterEach(() => {
  setActiveTenant(null)
  vi.clearAllMocks()
})

const message = 'You do not have permission to do this.'
const denied = () => refused('permission_denied')

// The same for the page of one (inactive) site, where the status is changed since slice 47 (AC-47.19).
async function openSiteAs(afterwards: typeof scene.tenants[number]) {
  scene.tenants = [asRole('Admin')]
  scene.other = (path) => (path.endsWith('/active') ? denied() : { status: 200, body: path === `/api/admin/sites/${depot.id}` ? { ...depot, isActive: false } : emptyBody(path) })
  serve()
  renderApp(`/app/sites/${depot.id}`)
  await screen.findByRole('heading', { name: depot.name })
  scene.tenants = [afterwards]
}

// An Admin opens the Sites page; by the time an action is sent the role was changed to `afterwards`.
async function openSitesAs(afterwards: typeof scene.tenants[number], refuse: (path: string) => boolean = (path) => path.startsWith('/api/admin/sites/') || path === '/api/admin/sites') {
  scene.tenants = [asRole('Admin')]
  scene.other = (path) => (refuse(path) ? denied() : { status: 200, body: path === '/api/admin/sites' ? [depot] : emptyBody(path) })
  serve()
  renderApp('/app/sites')
  await screen.findByRole('link', { name: depot.name })
  scene.tenants = [afterwards]
}

describe('AC-31.21 an action refused because the role changed', () => {
  it('says so where the action shows its errors, asks me again once, and the buttons follow the new role', async () => {
    await openSiteAs(asRole('Member'))
    const before = meCalls()

    fireEvent.click(screen.getByRole('button', { name: 'Reactivate' }))

    expect((await screen.findByRole('alert')).textContent).toBe(message)
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Edit site' })).toBeNull())
    expect(screen.queryByRole('button', { name: 'Reactivate' })).toBeNull()
    expect(screen.getByRole('alert').textContent).toBe(message)
    expect(within(screen.getByRole('complementary')).getByText('Member')).toBeTruthy()
    expect(meCalls() - before).toBe(1)
    // Nothing else on the page is lost.
    expect(screen.getByRole('heading', { name: depot.name })).toBeTruthy()
  })

  it('says so inside the open form, which stays open with what was typed', async () => {
    // The list and the create call share one path: the create call is refused once the form is sent.
    let sent = false
    await openSitesAs(asRole('Member'), (path) => sent && path === '/api/admin/sites')
    fireEvent.click(screen.getByRole('button', { name: 'New site' }))
    const sheet = within(await screen.findByRole('dialog', { name: 'New site' }))
    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'Hamilton Hub' } })
    fireEvent.change(sheet.getByLabelText('Address'), { target: { value: '5 Victoria St' } })

    sent = true
    fireEvent.click(sheet.getByRole('button', { name: 'Create site' }))

    expect((await sheet.findByRole('alert')).textContent).toBe(message)
    await waitFor(() => expect(meCalls()).toBe(2))
    expect(sheet.getByLabelText<HTMLInputElement>('Name').value).toBe('Hamilton Hub')
    expect(sheet.getByRole('alert').textContent).toBe(message)
  })

  it('shows the page without access when the new role no longer reads the area, and the menu follows', async () => {
    const rostering = { ...asRole('Member'), ...inRole('Member', ['employees.read']), role: 'Rostering' }
    await openSiteAs(rostering)

    fireEvent.click(screen.getByRole('button', { name: 'Reactivate' }))

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    const menu = within(screen.getByRole('navigation', { name: 'Main' }))
    expect(menu.getAllByRole('link').map((link) => link.textContent)).toEqual(['Dashboard', 'Employees'])
  })

  it('says so on a refused download, in place of the generic failure', async () => {
    const passport = { id: 'doc-1', documentTypeId: 2, documentTypeCode: 'IdDocs', originalFileName: 'passport.pdf', sizeBytes: 2048, createdAt: '2026-12-02T00:00:00Z', updatedAt: '2026-12-02T00:00:00Z' }
    scene.tenants = [asRole('Admin')]
    scene.other = (path) => (path.endsWith('/content') ? denied() : { status: 200, body: detailOf({ status: 'PendingReview', documents: [passport] }) })
    serve()
    renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    scene.tenants = [asRole('Member')]

    fireEvent.click(screen.getByRole('button', { name: 'Download passport.pdf' }))

    expect((await screen.findByText(message)).getAttribute('role')).toBe('alert')
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Download passport.pdf' })).toBeNull())
    expect(screen.getByText(message)).toBeTruthy()
  })

  // A refused upload turns the role into Member: the form goes, its message and the page stay (AC-31.21).
  it.each([
    ['candidate', `/app/candidates/${detailId}`, 'Ada Lovelace', detailOf({ status: 'PendingReview' })],
    ['employee', `/app/employees/${employeeId}`, 'Noor Khan', employeeDetailOf()],
  ])('keeps the message of a refused %s document upload after the form is withdrawn', async (_kind, url, heading, detail) => {
    scene.tenants = [asRole('Admin')]
    scene.other = (path) => (path.endsWith('/documents') ? denied() : { status: 200, body: path === url.replace('/app/candidates/', '/api/admin/candidates/').replace('/app/employees/', '/api/admin/employees/') ? detail : emptyBody(path) })
    serve()
    renderApp(url)
    await screen.findByRole('heading', { name: heading })
    scene.tenants = [asRole('Member')]
    const file = new File(['%PDF-1.4'], 'cv.pdf', { type: 'application/pdf' })

    fireEvent.change(screen.getByLabelText('PDF file'), { target: { files: [file] } })
    fireEvent.click(screen.getByRole('button', { name: 'Upload' }))

    expect((await screen.findByText(message)).getAttribute('role')).toBe('alert')
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Upload' })).toBeNull())
    expect(screen.queryByLabelText('PDF file')).toBeNull()
    expect(screen.getByText(message)).toBeTruthy()
  })

  it('shows a Member no upload form when the page opens', async () => {
    scene.tenants = [asRole('Member')]
    scene.other = (path) => ({ status: 200, body: path.startsWith('/api/admin/candidates/') ? detailOf({ status: 'PendingReview' }) : emptyBody(path) })
    serve()
    renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    expect(screen.queryByRole('button', { name: 'Upload' })).toBeNull()
    expect(screen.queryByText('Upload a document')).toBeNull()
  })

  it('asks me once when several requests are refused together', async () => {
    scene.tenants = [asRole('Admin')]
    scene.other = denied
    serve()
    renderApp('/app')
    await waitFor(() => expect(screen.getAllByRole('alert').length).toBeGreaterThan(0))
    await new Promise((resolve) => setTimeout(resolve, 50))

    // me once for the shell, once more after the refusals; the dashboard sent three requests that were all refused.
    expect(meCalls()).toBe(2)
  })

  it('does not ask me again for a refusal that comes right after the first answer', async () => {
    await openSiteAs(asRole('Admin'))
    const before = meCalls()

    fireEvent.click(screen.getByRole('button', { name: 'Reactivate' }))
    await screen.findByRole('alert')
    await waitFor(() => expect(meCalls() - before).toBe(1))
    fireEvent.click(screen.getByRole('button', { name: 'Reactivate' }))
    await waitFor(() => expect(screen.getByRole('alert').textContent).toBe(message))
    await new Promise((resolve) => setTimeout(resolve, 50))

    expect(meCalls() - before).toBe(1)
  })
})
