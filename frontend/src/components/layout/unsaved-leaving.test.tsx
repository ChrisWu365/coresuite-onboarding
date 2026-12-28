import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { getAccessToken, signOut } from '@/auth/userManager'
import { alpha, beta, openAccountMenu, openMenu, resetScene, scene, serve, switchButton } from '@/test/company-access'
import { open } from '@/test/candidate-detail'
import { templateOf } from '@/test/email-templates'
import { company, owners, servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'
import { discard, keepEditing, noQuestion, question } from '@/test/unsaved'
import { loadAccountSecurity, loadHome } from './page-load'

vi.mock('@/auth/userManager')
vi.mock('./page-load')

beforeEach(() => {
  resetScene()
  scene.other = (path) => ({ status: 200, body: path.includes('/email-templates/') ? templateOf() : [] })
})

afterEach(() => {
  setActiveTenant(null)
  vi.clearAllMocks()
})

const body = () => screen.getByLabelText<HTMLTextAreaElement>('Body')
const edit = (value: string) => fireEvent.change(body(), { target: { value } })
const breadcrumb = () => fireEvent.click(within(screen.getByRole('main')).getByRole('link', { name: 'Email templates' }))

async function editor() {
  const router = renderApp('/app/email-templates/Invitation')
  await screen.findByLabelText('Body')
  return router
}

describe('AC-48.17 leaving the email template editor', () => {
  it('AC-48.17 asks on a link; Keep editing stays, Discard goes there', async () => {
    serve()
    const router = await editor()
    edit('New text {{Link}}')

    breadcrumb()
    await keepEditing()
    await waitFor(() => expect(noQuestion()).toBe(true))
    expect(router.state.location.pathname).toBe('/app/email-templates/Invitation')
    expect(body().value).toBe('New text {{Link}}')
    breadcrumb()
    await discard()

    await waitFor(() => expect(router.state.location.pathname).toBe('/app/email-templates'))
  })

  it('AC-48.17 asks before signing out', async () => {
    serve()
    await editor()
    edit('New text {{Link}}')

    fireEvent.click(within(await openAccountMenu()).getByRole('menuitem', { name: 'Sign out' }))
    await question()
    expect(signOut).not.toHaveBeenCalled()
    await discard()

    expect(signOut).toHaveBeenCalledOnce()
  })

  it.each(['Sign out', 'Account security'])('AC-48.14 "Keep editing" after %s puts the focus back on the menu button', async (item) => {
    serve()
    await editor()
    edit('New text {{Link}}')
    const trigger = () => screen.getByRole('button', { name: /^Account/, hidden: true })

    fireEvent.click(within(await openAccountMenu()).getByRole('menuitem', { name: item }))
    await keepEditing()

    await waitFor(() => expect(noQuestion()).toBe(true))
    await waitFor(() => expect(document.activeElement).toBe(trigger()))
  })

  it('AC-48.14 "Keep editing" after switching company puts the focus back on the switcher', async () => {
    scene.tenants = [alpha, beta]
    serve()
    await editor()
    edit('New text {{Link}}')
    const trigger = await switchButton('Alpha Ltd')
    openMenu(trigger)
    fireEvent.click(within(await screen.findByRole('menu', { name: 'Workspaces' })).getByRole('menuitemradio', { name: /Beta/ }))

    await keepEditing()

    await waitFor(() => expect(noQuestion()).toBe(true))
    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('button', { name: /^Workspace: Alpha Ltd/, hidden: true })))
  })

  it('AC-48.17 asks before the plain link to Account security, and lets a new-tab click through', async () => {
    serve()
    await editor()
    edit('New text {{Link}}')
    const link = async () => within(await openAccountMenu()).getByRole('menuitem', { name: 'Account security' })

    const newTab = new MouseEvent('click', { bubbles: true, cancelable: true, ctrlKey: true })
    fireEvent(await link(), newTab)
    expect(noQuestion()).toBe(true)
    await waitFor(() => expect(screen.queryByRole('menu')).toBeNull())
    fireEvent.click(await link())
    await question()
    expect(loadAccountSecurity).not.toHaveBeenCalled()
    await discard()

    expect(loadAccountSecurity).toHaveBeenCalledOnce()
  })

  it('AC-48.17 asks before switching company, and stores the new company only after Discard', async () => {
    scene.tenants = [alpha, beta]
    serve()
    await editor()
    edit('New text {{Link}}')
    const choose = async () => {
      openMenu(await switchButton('Alpha Ltd'))
      fireEvent.click(within(await screen.findByRole('menu', { name: 'Workspaces' })).getByRole('menuitemradio', { name: /Beta/ }))
    }

    await choose()
    await keepEditing()
    expect(loadHome).not.toHaveBeenCalled()
    expect(sessionStorage.getItem('coresuite.company')).not.toBe(beta.id)
    await choose()
    await discard()

    expect(loadHome).toHaveBeenCalledOnce()
    expect(sessionStorage.getItem('coresuite.company')).toBe(beta.id)
  })

  it('AC-48.17 never asks a reader without emails.manage', async () => {
    vi.mocked(getAccessToken).mockResolvedValue('token-123')
    scene.tenants = [{ ...alpha, permissions: ['emails.read'], role: 'Member', isOwner: false }]
    serve()
    const router = await editor()
    edit('Typed into a read-only field')

    breadcrumb()

    await waitFor(() => expect(router.state.location.pathname).toBe('/app/email-templates'))
    expect(noQuestion()).toBe(true)
  })
})

describe('AC-48.18 forms on a page', () => {
  it('AC-48.18 asks when a candidate page is left with a chosen document', async () => {
    await open('PendingReview')
    fireEvent.change(screen.getByLabelText('PDF file'), { target: { files: [new File(['%PDF'], 'id.pdf', { type: 'application/pdf' })] } })

    fireEvent.click(within(screen.getByRole('main')).getByRole('link', { name: 'Candidates' }))

    await question()
  })

  it('AC-48.18 asks when the console is left with a typed owner invitation', async () => {
    servePlatform({ companies: [company('t-new', 'Totara Staffing', { status: 'Trial', activeMembers: 0, owner: owners.none })] })
    const router = renderApp('/platform/t-new')
    fireEvent.change(await screen.findByLabelText('Owner email'), { target: { value: 'mere@example.com' } })

    fireEvent.click(within(screen.getByRole('main')).getByRole('link', { name: 'Companies' }))

    await question()
    expect(router.state.location.pathname).toBe('/platform/t-new')
  })

  it('AC-48.16 does not ask when saving a new company opens its page', async () => {
    servePlatform()
    const router = renderApp('/platform')
    fireEvent.click(await screen.findByRole('button', { name: 'New company' }))
    const sheet = within(await screen.findByRole('dialog', { name: 'New company' }))
    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'Totara Staffing' } })

    fireEvent.click(sheet.getByRole('button', { name: 'Create company' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/platform/t-new'))
    expect(noQuestion()).toBe(true)
  })
})
