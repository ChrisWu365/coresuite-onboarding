import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import { depot } from '@/test/sites'
import { emptyBody } from '@/test/paged'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const assignment = (id: string) => ({ id, employeeId: `e-${id}`, employeeName: `Person ${id}`, siteId: depot.id, siteName: depot.name, startDate: '2026-12-01', endDate: null, isActive: true })
type Put = { status: number; body?: unknown }

function serveSite({ people = 2, puts = [{ status: 200 }] as Put[], assignmentsFail = false, isActive = true } = {}) {
  const sent: unknown[] = []
  let active = isActive
  mockApi((method, url, body) => {
    if (method === 'PUT') {
      sent.push(body)
      const reply = puts.shift() ?? { status: 200 }
      if (reply.status !== 200) return reply
      active = (body as { isActive: boolean }).isActive
      return { status: 200, body: { ...depot, isActive: active } }
    }
    if (url.pathname.endsWith('/assignments')) return assignmentsFail ? { status: 500 } : { status: 200, body: Array.from({ length: people }, (_, i) => assignment(String(i))) }
    if (url.pathname === `/api/admin/sites/${depot.id}`) return { status: 200, body: { ...depot, isActive: active } }
    return { status: 200, body: emptyBody(url.pathname) }
  })
  return sent
}

const conflict = (count: number): Put => ({ status: 409, body: { errors: { status: ['Assignments.'] }, activeAssignmentCount: count } })
const openDialog = async () => {
  fireEvent.click(await screen.findByRole('button', { name: 'Deactivate' }))
  return within(await screen.findByRole('dialog', { name: `Deactivate ${depot.name}` }))
}
const enabled = async (name: string) => {
  const button = await screen.findByRole<HTMLButtonElement>('button', { name })
  await waitFor(() => expect(button.disabled).toBe(false))
  return button
}

describe('site deactivation', () => {
  it('AC-47.20 states how many assignments end, and sends that number', async () => {
    const sent = serveSite()
    renderApp(`/app/sites/${depot.id}`)
    const dialog = await openDialog()
    await waitFor(() => expect(screen.getByRole('dialog').textContent).toContain('2 current assignments will end today.'))
    expect(dialog.getByRole('button', { name: 'Deactivate and end assignments' }).className).toContain('text-danger')
    fireEvent.click(dialog.getByRole('button', { name: 'Deactivate and end assignments' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(sent).toEqual([{ isActive: false, endActiveAssignments: true, expectedAssignmentCount: 2 }])
  })

  it('AC-47.20 says that nobody is assigned, and Cancel changes nothing', async () => {
    const sent = serveSite({ people: 0 })
    renderApp(`/app/sites/${depot.id}`)
    const dialog = await openDialog()
    await waitFor(() => expect(screen.getByRole('dialog').textContent).toContain('Nobody is assigned to this site now.'))
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(sent).toEqual([])
  })

  it.each([
    [3, '3 current assignments will end today.'],
    [0, 'Nobody is assigned to this site now.'],
  ])('AC-47.26 when the number has become %s the dialog stays open, shows it and asks again', async (count, text) => {
    const sent = serveSite({ puts: [conflict(count), { status: 200 }] })
    renderApp(`/app/sites/${depot.id}`)
    await openDialog()
    fireEvent.click(await enabled('Deactivate and end assignments'))
    expect((await screen.findByRole('alert')).textContent).toContain('The number of assignments has changed.')
    expect(screen.getByRole('dialog').textContent).toContain(text)
    fireEvent.click(await enabled(count > 0 ? 'Deactivate and end assignments' : 'Deactivate'))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(sent[1]).toEqual({ isActive: false, endActiveAssignments: count > 0, expectedAssignmentCount: count })
  })

  it('AC-47.26 a member who cannot read employees sends without ending first, then confirms the number', async () => {
    signInAs('Member', ['sites.read', 'sites.manage'])
    const sent = serveSite({ puts: [conflict(4), { status: 200 }] })
    renderApp(`/app/sites/${depot.id}`)
    await openDialog()
    fireEvent.click(await enabled('Deactivate'))
    expect((await screen.findByRole('alert')).textContent).toContain('This site has current assignments.')
    fireEvent.click(await enabled('Deactivate and end assignments'))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(sent).toEqual([
      { isActive: false, endActiveAssignments: false },
      { isActive: false, endActiveAssignments: true, expectedAssignmentCount: 4 },
    ])
  })

  it('AC-47.20 claims no number, and cannot be confirmed, when the assignments did not load', async () => {
    serveSite({ assignmentsFail: true })
    renderApp(`/app/sites/${depot.id}`)
    const dialog = await openDialog()
    await waitFor(() => expect(screen.getByRole('dialog').textContent).toContain('Could not load the number of assignments.'))
    expect(screen.getByRole('dialog').textContent).not.toContain('Nobody is assigned')
    expect(dialog.getByRole<HTMLButtonElement>('button', { name: 'Deactivate' }).disabled).toBe(true)
  })

  it('AC-47.21 keeps the dialog and the status when the confirmed deactivation fails', async () => {
    serveSite({ puts: [{ status: 500, body: { title: 'Server error' } }] })
    renderApp(`/app/sites/${depot.id}`)
    await openDialog()
    fireEvent.click(await enabled('Deactivate and end assignments'))
    expect((await screen.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
    expect(screen.getByRole('dialog')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Deactivate', hidden: true })).toBeTruthy()
  })

  it('AC-47.21 reactivates without a confirmation, and shows a failure', async () => {
    const sent = serveSite({ isActive: false, puts: [{ status: 409, body: { errors: { status: ['Not now.'] } } }] })
    renderApp(`/app/sites/${depot.id}`)
    fireEvent.click(await screen.findByRole('button', { name: 'Reactivate' }))
    expect((await screen.findByRole('alert')).textContent).toBe('Not now.')
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(sent).toEqual([{ isActive: true, endActiveAssignments: false }])
  })

  it('AC-47.21 reactivates at once, then shows the new status and offers Deactivate', async () => {
    const sent = serveSite({ isActive: false })
    renderApp(`/app/sites/${depot.id}`)
    const reactivate = await screen.findByRole('button', { name: 'Reactivate' })
    const badge = () => screen.getByRole('heading', { level: 1, name: depot.name }).nextElementSibling?.textContent
    expect(badge()).toBe('Inactive')
    fireEvent.click(reactivate)
    await waitFor(() => expect(badge()).toBe('Active'))
    expect(screen.getByRole('button', { name: 'Deactivate' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Reactivate' })).toBeNull()
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(sent).toEqual([{ isActive: true, endActiveAssignments: false }])
  })

  it('AC-47.21 offers no button without the manage permission', async () => {
    signInAs('Member')
    serveSite()
    renderApp(`/app/sites/${depot.id}`)
    await screen.findByRole('heading', { name: depot.name })
    expect(screen.queryByRole('button', { name: /^(Deactivate|Reactivate)$/ })).toBeNull()
  })
})
