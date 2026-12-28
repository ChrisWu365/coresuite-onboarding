import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { alpha, co, openMenu, requests, switchButton } from '@/test/company-access'
import { company, dialogClosed, openDialog, servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

afterEach(() => {
  setActiveTenant(null)
  localStorage.clear()
  sessionStorage.clear()
  vi.clearAllMocks()
})

/** The administrator's own company, t-alpha, opened in the console. */
async function openOwn(over: Parameters<typeof company>[2] = {}) {
  const own = company('t-alpha', 'Alpha Ltd', over)
  servePlatform({ companies: [own], tenants: [co('t-alpha', 'Alpha Ltd', { status: own.status, hasAccess: own.hasAccess })] })
  renderApp('/platform/t-alpha')
  await screen.findByRole('heading', { name: own.name, level: 1 })
}

/** Holds (or fails) the next `me` answers, so that a click can be faster than the read that follows a change. */
function holdMe(answer?: () => Response) {
  const serve = vi.mocked(fetch).getMockImplementation()!
  let release = () => {}
  const held = new Promise<void>((resolve) => (release = resolve))
  vi.mocked(fetch).mockImplementation(async (input, init) => {
    if (new URL((input as Request).url).pathname !== '/api/admin/me') return serve(input, init)
    if (answer) return answer()
    await held
    return serve(input, init)
  })
  return () => release()
}

const companyRequests = () => requests().filter((request) => request.headers.get('X-Tenant-Id'))

async function activate() {
  const dialog = await openDialog('Change status', 'Change status of Alpha Ltd')
  fireEvent.click(dialog.getByRole('button', { name: 'Activate company' }))
  await dialogClosed()
  await screen.findByText('Status changed')
}

const back = (name = 'Alpha Ltd') => fireEvent.click(screen.getByRole('link', { name: `Back to ${name}` }))

describe('back to the own company after changing it in the console', () => {
  it('AC-45.11 opens the dashboard of a company that was suspended and is active again, even before `me` has answered', async () => {
    await openOwn({ status: 'Suspended' })
    const release = holdMe()
    await activate()

    back()

    expect(await screen.findByText('Loading your company…')).toBeTruthy()
    expect(screen.queryByRole('heading', { name: /Access for/ })).toBeNull()
    release()
    expect(await screen.findByRole('navigation', { name: 'Main' })).toBeTruthy()
  })

  it('AC-45.11 opens the dashboard of an expired company once its last day was moved', async () => {
    await openOwn({ hasAccess: false, expiresOn: '2020-01-31' })
    const dialog = await openDialog('Change last day', 'Change last day')
    fireEvent.change(dialog.getByLabelText('Last day with access'), { target: { value: '2999-01-01' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))
    await dialogClosed()

    back()

    expect(await screen.findByRole('navigation', { name: 'Main' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: /Access for/ })).toBeNull()
  })

  it('AC-45.11 shows the new name in "Back to" and in the workspace switcher after a rename', async () => {
    await openOwn()
    const dialog = await openDialog('Rename', 'Rename company')
    fireEvent.change(dialog.getByLabelText('Name'), { target: { value: 'Alpha Group' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))
    await dialogClosed()

    expect(await screen.findByRole('link', { name: 'Back to Alpha Group' })).toBeTruthy()
    openMenu(await switchButton('Platform Admin'))
    expect(within(await screen.findByRole('menu')).getByRole('menuitemradio', { name: 'Alpha Group' })).toBeTruthy()
  })

  it('AC-45.11 shows the blocked page after suspending the own company, without mounting the workspace first', async () => {
    servePlatform({ companies: [company('t-alpha', 'Alpha Ltd')], tenants: [alpha] })
    renderApp('/app/sites') // the workspace has been open with access
    openMenu(await switchButton('Alpha Ltd'))
    fireEvent.click(await screen.findByRole('menuitemradio', { name: 'Platform Admin' }))
    fireEvent.click(await screen.findByRole('link', { name: 'Alpha Ltd' }))
    await screen.findByRole('heading', { name: 'Alpha Ltd', level: 1 })
    const release = holdMe()
    const dialog = await openDialog('Change status', 'Change status of Alpha Ltd')
    fireEvent.click(dialog.getByRole('radio', { name: /^Suspended/ }))
    fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: 'Unpaid' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Suspend company' }))
    await dialogClosed()
    const sent = companyRequests().length

    back()
    await screen.findByText('Loading your company…')
    release()

    expect(await screen.findByRole('heading', { name: 'Access for Alpha Ltd is suspended' })).toBeTruthy()
    expect(companyRequests()).toHaveLength(sent)
  })

  it('AC-34.10 still reports the change as made, and keeps the console, when `me` cannot be read afterwards', async () => {
    await openOwn({ status: 'Suspended' })
    holdMe(() => new Response(JSON.stringify({ title: 'Boom' }), { status: 500, headers: { 'Content-Type': 'application/json' } }))

    await activate()

    await waitFor(() => expect(screen.getAllByText('Boom').length).toBeGreaterThan(0))
    expect(screen.getByText('Status changed')).toBeTruthy()
    expect(screen.getByRole('navigation', { name: 'Platform' })).toBeTruthy()
    expect(screen.getByRole('heading', { name: 'Alpha Ltd', level: 1 })).toBeTruthy()
  })

  it('AC-45.11 opens on the last known answer, and does not wait for ever, when `me` cannot be read', async () => {
    await openOwn({ status: 'Suspended' })
    holdMe(() => new Response(JSON.stringify({ title: 'Boom' }), { status: 500, headers: { 'Content-Type': 'application/json' } }))
    await activate()

    back()

    expect(await screen.findByRole('heading', { name: 'Access for Alpha Ltd is suspended' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Check again' })).toBeTruthy()
    expect(screen.queryByText('Loading your company…')).toBeNull()
  })
})
