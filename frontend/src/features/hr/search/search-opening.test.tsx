import { screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import { openBox, pressShortcut, serveSearch, sidebarButton, typeIn } from '@/test/search'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  localStorage.clear()
})

const box = () => screen.queryByRole('dialog', { name: 'Search' })
const pageShown = () => screen.findByRole('heading', { level: 1, name: 'Sites' })

describe('opening the search', () => {
  it('AC-59.1 names exactly the areas the member holds, without an email hint where no person is searched', async () => {
    signInAs('Admin', ['sites.read', 'hs.read'])
    serveSearch()
    renderApp('/app/sites')

    const { dialog, field } = await openBox()

    expect(field.placeholder).toBe('Search sites, H&S documents')
    expect(field.getAttribute('aria-label')).toBe('Search sites, H&S documents')
    expect(within(dialog).queryByText(/whole address/)).toBeNull()
  })

  it('AC-59.1 names all five areas for an owner and gives the email hint', async () => {
    serveSearch()
    renderApp('/app/sites')

    const { dialog, field } = await openBox()

    expect(field.placeholder).toBe('Search employees, candidates, sites, H&S documents, contract templates')
    expect(within(dialog).getByText('To find someone by email, enter the whole address.')).toBeTruthy()
  })

  it('AC-59.1 has no button and no shortcut without any of the five permissions', async () => {
    signInAs('Admin', ['members.read'])
    serveSearch()
    renderApp('/app/members')
    await screen.findByRole('navigation', { name: 'Main' })

    expect(pressShortcut()).toBe(true)

    expect(screen.queryAllByRole('button', { name: 'Search' })).toHaveLength(0)
    expect(box()).toBeNull()
  })

  it('AC-59.15 opens by the button, with the focus in the field, and announces the shortcut', async () => {
    serveSearch()
    renderApp('/app/sites')
    const button = await sidebarButton()

    const { field } = await openBox()

    expect(button.getAttribute('aria-keyshortcuts')).toBe('Control+/')
    expect(button.textContent).toContain('Ctrl /')
    await waitFor(() => expect(document.activeElement).toBe(field))
  })

  it('AC-59.15 has the button in the icon rail and in the phone bar', async () => {
    localStorage.setItem('coresuite.sidebar-collapsed', 'true')
    serveSearch()
    renderApp('/app/sites')

    const rail = await sidebarButton()

    expect(rail.getAttribute('aria-label')).toBe('Search')
    expect(screen.getAllByRole('button', { name: 'Search' })).toHaveLength(2)
  })

  it('AC-59.15 opens with Ctrl and "/", also with Shift, and prevents the browser default', async () => {
    serveSearch()
    renderApp('/app/sites')
    await pageShown()

    const passed = pressShortcut(document.body, { shiftKey: true })

    expect(passed).toBe(false)
    expect(await screen.findByRole('dialog', { name: 'Search' })).toBeTruthy()
  })

  it.each([
    ['Alt', { altKey: true }],
    ['Meta', { metaKey: true }],
    ['no Ctrl', { ctrlKey: false }],
  ])('AC-59.15 ignores "/" with %s', async (_name, over) => {
    serveSearch()
    renderApp('/app/sites')
    await pageShown()

    expect(pressShortcut(document.body, over)).toBe(true)
    expect(box()).toBeNull()
  })

  it.each(['input', 'textarea', 'select', 'div'])('AC-59.15 does nothing while the focus is in a %s that takes input', async (tag) => {
    serveSearch()
    renderApp('/app/sites')
    await pageShown()
    const element = document.body.appendChild(document.createElement(tag))
    if (tag === 'div') element.setAttribute('contenteditable', 'true')

    expect(pressShortcut(element)).toBe(true)
    expect(box()).toBeNull()
    element.remove()
  })

  it.each(['dialog', 'alertdialog', 'menu'])('AC-59.15 does nothing while a %s is open', async (role) => {
    serveSearch()
    renderApp('/app/sites')
    await pageShown()
    const overlay = document.body.appendChild(document.createElement('div'))
    overlay.setAttribute('role', role)

    expect(pressShortcut()).toBe(true)
    expect(box()).toBeNull()
    overlay.remove()
  })

  it('AC-59.16 returns the focus to the button on Escape, and forgets the text', async () => {
    serveSearch()
    renderApp('/app/sites')
    const button = await sidebarButton()
    button.focus()
    const { field } = await openBox()
    typeIn(field, 'mia')

    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))

    await waitFor(() => expect(box()).toBeNull())
    await waitFor(() => expect(document.activeElement).toBe(button))
    expect((await openBox()).field.value).toBe('')
  })

  it('AC-59.16 returns the focus to the page when nothing had it', async () => {
    serveSearch()
    renderApp('/app/sites')
    await pageShown()
    pressShortcut()
    const dialog = await screen.findByRole('dialog', { name: 'Search' })

    within(dialog).getByRole('button', { name: 'Close' }).click()

    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('main')))
  })

  it('AC-59.6 sends nothing for one character and stops at 254', async () => {
    const { requests } = serveSearch()
    renderApp('/app/sites')
    const { field, box: inside } = await openBox()

    typeIn(field, ' m ')
    await new Promise((resolve) => setTimeout(resolve, 450))

    expect(requests).toHaveLength(0)
    expect(inside.getByText('Type at least 2 characters of a name.')).toBeTruthy()
    expect(field.maxLength).toBe(254)
  })
})
