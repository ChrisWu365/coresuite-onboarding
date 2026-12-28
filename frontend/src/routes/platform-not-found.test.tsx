import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { paths } from '@/test/company-access'
import { servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

describe('an unknown address in the console', () => {
  it('AC-45.2 AC-45.19 shows "Page not found" inside the console shell, with the way home to /platform', async () => {
    servePlatform()
    renderApp('/platform/t-kauri/nothing')

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeTruthy()
    expect(screen.getByRole('navigation', { name: 'Platform' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Go home' }).getAttribute('href')).toBe('/platform')
    expect(paths().filter((path) => path.startsWith('/api/platform'))).toEqual([])
  })

  it('AC-45.3 refuses it without the platform right', async () => {
    servePlatform({ platformAdmin: false })
    renderApp('/platform/t-kauri/nothing')

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
  })
})
