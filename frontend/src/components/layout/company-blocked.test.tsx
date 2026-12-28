import { fireEvent, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { signOut } from '@/auth/userManager'
import { alpha, expired, openMenu, paths, resetScene, scene, serve, suspended, switchButton } from '@/test/company-access'
import { renderApp } from '@/test/render-app'
import { loadHome, reloadPage } from './page-load'

vi.mock('@/auth/userManager')
vi.mock('./page-load')

beforeEach(resetScene)

afterEach(() => {
  setActiveTenant(null)
  vi.clearAllMocks()
})

describe('a company without access', () => {
  it.each([
    ['suspended', suspended, 'Access for Summit Ltd is suspended'],
    ['expired', expired, 'Access for Coastal Ltd has expired'],
  ])('AC-29.32 says so when the company is %s, offers sign out, and loads nothing else', async (_name, company, heading) => {
    scene.tenants = [company]
    serve()
    renderApp('/app/sites')

    expect(await screen.findByRole('heading', { name: heading })).toBeTruthy()
    expect(screen.queryByText('Anything you had not saved was lost.')).toBeNull()
    expect(screen.queryByRole('complementary')).toBeNull()
    expect(screen.queryByRole('button', { name: /Switch workspace/ })).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))
    expect(signOut).toHaveBeenCalledOnce()
    expect(paths()).toEqual(['/api/admin/me'])
  })

  it('AC-29.32 AC-37.12 offers the switcher when the user has another company', async () => {
    scene.tenants = [alpha, suspended]
    sessionStorage.setItem('coresuite.company', 't-susp')
    serve()
    renderApp('/app/sites')

    openMenu(await switchButton('Summit Ltd'))
    fireEvent.click(await screen.findByRole('menuitemradio', { name: 'Alpha Ltd' }))

    expect(loadHome).toHaveBeenCalledOnce()
  })

  it('AC-37.10 "Check again" says when there is still no access, and opens the application once access has returned', async () => {
    scene.tenants = [suspended]
    serve()
    renderApp('/app/sites')
    fireEvent.click(await screen.findByRole('button', { name: 'Check again' }))
    expect((await screen.findByRole('status')).textContent).toBe('There is still no access. Checked just now.')
    expect(reloadPage).not.toHaveBeenCalled()

    scene.tenants = [{ ...suspended, status: 'Active', hasAccess: true }]
    fireEvent.click(screen.getByRole('button', { name: 'Check again' }))

    await waitFor(() => expect(reloadPage).toHaveBeenCalledOnce())
  })

  it('AC-37.10 "Check again" shows the message of a failed request and can be tried again', async () => {
    scene.tenants = [suspended]
    serve()
    renderApp('/app/sites')
    const button = await screen.findByRole('button', { name: 'Check again' })
    scene.meReply = () => ({ status: 500, body: { title: 'Boom' } })

    fireEvent.click(button)

    expect((await screen.findByRole('alert')).textContent).toBe('Boom')
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Check again' }).disabled).toBe(false)
  })

  it('AC-37.10 "Check again" is disabled and announces that it is checking while the request runs', async () => {
    scene.tenants = [suspended]
    serve()
    renderApp('/app/sites')
    const button = await screen.findByRole('button', { name: 'Check again' })
    scene.meReply = undefined
    vi.mocked(fetch).mockImplementation(() => new Promise(() => undefined))

    fireEvent.click(button)

    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Check again' }).disabled).toBe(true)
    expect(screen.getByRole('status').textContent).toBe('Checking…')
  })
})

describe('a user without a company', () => {
  it('AC-29.32 AC-37.13 sees the page with sign out, and "Check again" opens the application once a company exists', async () => {
    scene.tenants = []
    serve()
    renderApp('/app/sites')
    expect(await screen.findByText('You do not belong to a company yet.')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'Check again' }))
    expect((await screen.findByRole('status')).textContent).toBe('You have not been added yet. Checked just now.')
    expect(reloadPage).not.toHaveBeenCalled()

    scene.tenants = [alpha]
    fireEvent.click(screen.getByRole('button', { name: 'Check again' }))

    await waitFor(() => expect(reloadPage).toHaveBeenCalledOnce())
  })

  it('AC-37.10 AC-37.13 loads the app afresh when the first company has no access, instead of opening it in place', async () => {
    scene.tenants = []
    serve()
    renderApp('/app/sites')
    await screen.findByText('You do not belong to a company yet.')
    scene.tenants = [suspended]

    fireEvent.click(screen.getByRole('button', { name: 'Check again' }))

    await waitFor(() => expect(loadHome).toHaveBeenCalledOnce())
    expect(screen.queryByText(/Access for/)).toBeNull()
  })
})
