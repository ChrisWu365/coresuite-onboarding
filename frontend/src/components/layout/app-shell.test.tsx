import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { adminUser, mockApiResponse, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockApiResponse(200, adminUser)
})

describe('AppShell', () => {
  it('lists every navigation item, with Sites as the only link', async () => {
    renderApp('/sites')

    const sidebar = within(await screen.findByRole('complementary'))
    for (const label of ['Dashboard', 'Candidates', 'Employees', 'Contracts', 'H&S Docs']) {
      expect(sidebar.getByText(label).getAttribute('aria-disabled')).toBe('true')
    }
    const links = sidebar.getAllByRole('link')
    expect(links).toHaveLength(1)
    expect(links[0]!.textContent).toBe('Sites')
    expect(links[0]!.getAttribute('href')).toBe('/sites')
  })

  it('highlights the active link and names the page in the breadcrumb', async () => {
    renderApp('/sites')

    const breadcrumb = await screen.findByRole('navigation', { name: 'Breadcrumb' })
    expect(breadcrumb.textContent).toBe('CoreSuite/Sites')
    expect(screen.getByRole('link', { name: 'Sites' }).className).toContain('text-indigo-600')
  })

  it('shows the signed-in user at the bottom of the sidebar', async () => {
    renderApp('/sites')

    const sidebar = within(await screen.findByRole('complementary'))
    expect(await sidebar.findByText('admin@example.com')).toBeTruthy()
    expect(sidebar.getByRole('button', { name: 'Sign out' })).toBeTruthy()
  })
})
