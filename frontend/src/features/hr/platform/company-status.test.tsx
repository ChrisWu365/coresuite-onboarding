import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { company, dialogClosed, harbour, kauri, northside, openDialog, refusal, servePlatform, summit } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const stale = refusal(409, 'tenant_stale', { status: ['This company was changed by someone else. Reload and try again.'] })

describe('change status', () => {
  it.each([
    ['Trial', kauri, ['Active', 'Suspended']],
    ['Active', harbour, ['Past due', 'Suspended']],
    ['Past due', northside, ['Active', 'Suspended']],
    ['Suspended', summit, ['Active']],
  ])('AC-34.11 offers only the changes the state machine allows from %s', async (_from, source, offered) => {
    servePlatform({ companies: [source] })
    renderApp(`/platform/${source.id}`)
    await screen.findByRole('heading', { name: source.name, level: 1 })
    const dialog = await openDialog('Change status', `Change status of ${source.name}`)

    expect(dialog.getAllByRole('radio').map((radio) => radio.querySelector('span:last-child > span')?.textContent)).toEqual(offered)
    expect(dialog.getAllByRole('radio')[0]?.getAttribute('aria-checked')).toBe('true')
  })

  it('AC-34.11 follows allowedStatuses from the server, not a table of its own', async () => {
    servePlatform({ companies: [{ ...harbour, allowedStatuses: ['Suspended'] }] })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    const dialog = await openDialog('Change status', 'Change status of Harbour Crew')

    expect(dialog.getAllByRole('radio')).toHaveLength(1)
  })

  it('AC-34.10 says what the change does, and takes an optional note that is sent with the version', async () => {
    const api = servePlatform({ companies: [{ ...summit, version: 4 }] })
    renderApp('/platform/t-summit')
    await screen.findByRole('heading', { name: 'Summit Staffing', level: 1 })
    const dialog = await openDialog('Change status', 'Change status of Summit Staffing')

    expect(dialog.getByText('Current status: Suspended.')).toBeTruthy()
    expect(dialog.getByText('Access is restored; nothing was changed.')).toBeTruthy()
    fireEvent.change(dialog.getByLabelText('Note (optional)'), { target: { value: ' paid in full ' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Activate company' }))

    await dialogClosed()
    expect(await screen.findByText('Status changed')).toBeTruthy()
    expect(screen.getByText('Summit Staffing is active. Its data is unchanged.')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'POST', path: '/api/platform/tenants/t-summit/status', body: { status: 'Active', reason: 'paid in full', version: 4 } }])
    expect(within(screen.getByRole('heading', { name: 'Summary' }).closest('section')!).getByText('Active')).toBeTruthy()
  })

  it('AC-34.10 sends no note when the field is empty', async () => {
    const api = servePlatform()
    renderApp('/platform/t-kauri')
    await screen.findByRole('heading', { name: 'Kauri Crew', level: 1 })
    const dialog = await openDialog('Change status', 'Change status of Kauri Crew')

    expect(dialog.getByText('The trial ends; members keep working as before.')).toBeTruthy()
    fireEvent.click(dialog.getByRole('button', { name: 'Activate company' }))

    await screen.findByText('Status changed')
    expect(api.writes()[0]?.body).toEqual({ status: 'Active', reason: null, version: 1 })
  })

  it('AC-34.10 needs a reason for suspending, asks for it before sending, and the button is the danger one', async () => {
    const api = servePlatform({ companies: [harbour] })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    const dialog = await openDialog('Change status', 'Change status of Harbour Crew')

    fireEvent.click(dialog.getByRole('radio', { name: /^Suspended/ }))
    expect(dialog.getByText('Members and portal links are blocked; emails wait.')).toBeTruthy()
    expect(dialog.getByLabelText('Reason')).toBeTruthy()
    expect(dialog.getByText('Kept in the company history.')).toBeTruthy()
    const suspend = dialog.getByRole('button', { name: 'Suspend company' })
    expect(suspend.className).toContain('text-danger')
    fireEvent.click(suspend)

    expect(await dialog.findByText('Give a reason for suspending.')).toBeTruthy()
    expect(api.writes()).toEqual([])
    fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: 'Unpaid invoice' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Suspend company' }))

    await dialogClosed()
    expect(await screen.findByText('Harbour Crew is suspended. Its members and portal links are blocked from their next request.')).toBeTruthy()
    expect(api.writes()[0]?.body).toEqual({ status: 'Suspended', reason: 'Unpaid invoice', version: 1 })
  })

  it('AC-34.10 drops the missing-reason message when another target is chosen', async () => {
    servePlatform({ companies: [harbour] })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    const dialog = await openDialog('Change status', 'Change status of Harbour Crew')

    fireEvent.click(dialog.getByRole('radio', { name: /^Suspended/ }))
    fireEvent.click(dialog.getByRole('button', { name: 'Suspend company' }))
    await dialog.findByText('Give a reason for suspending.')
    fireEvent.click(dialog.getByRole('radio', { name: /^Past due/ }))

    expect(dialog.queryByText('Give a reason for suspending.')).toBeNull()
    expect(dialog.getByRole('button', { name: 'Mark as past due' })).toBeTruthy()
  })

  it('AC-34.11 shows a refused transition (409) inside the dialog', async () => {
    servePlatform({ writes: { 'POST /api/platform/tenants/t-harbour/status': refusal(409, 'tenant_transition_refused', { status: ['This change is not allowed from the current status.'] }) } })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    const dialog = await openDialog('Change status', 'Change status of Harbour Crew')

    fireEvent.click(dialog.getByRole('button', { name: 'Mark as past due' }))

    expect(await dialog.findByText('This change is not allowed from the current status.')).toBeTruthy()
    expect(screen.queryByText('This company was changed by someone else')).toBeNull()
  })

  it('AC-34.13 offers Reload when the status changed meanwhile', async () => {
    servePlatform({ writes: { 'POST /api/platform/tenants/t-harbour/status': stale } })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    const dialog = await openDialog('Change status', 'Change status of Harbour Crew')

    fireEvent.click(dialog.getByRole('button', { name: 'Mark as past due' }))

    await dialogClosed()
    expect(await screen.findByRole('button', { name: 'Reload' })).toBeTruthy()
  })

  it('AC-34.10 reactivates a suspended company that was a trial: the API sets Active', async () => {
    const api = servePlatform({ companies: [company('t-x', 'Was Trial', { status: 'Suspended' })] })
    renderApp('/platform/t-x')
    await screen.findByRole('heading', { name: 'Was Trial', level: 1 })
    const dialog = await openDialog('Change status', 'Change status of Was Trial')

    expect(dialog.getAllByRole('radio')).toHaveLength(1)
    fireEvent.click(dialog.getByRole('button', { name: 'Activate company' }))

    await screen.findByText('Status changed')
    expect((api.writes()[0]?.body as { status: string }).status).toBe('Active')
  })
})
