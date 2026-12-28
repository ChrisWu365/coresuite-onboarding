import { screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { routeTree } from '@/routeTree.gen'
import { paths } from '@/test/company-access'
import { mockSignedInApi, renderApp } from '@/test/render-app'
import { createRouter } from '@tanstack/react-router'

vi.mock('@/auth/userManager')

// The options object belongs to the shared route tree, so the declaration is taken away for this file only.
const sites = createRouter({ routeTree }).routesById['/app/sites/']
const declared = sites.options.staticData

afterEach(() => {
  sites.options.staticData = declared
})

describe('a page without a declaration', () => {
  it('AC-45.5 is refused even to an Owner, and asks for nothing', async () => {
    vi.mocked(getAccessToken).mockResolvedValue('token-123')
    mockSignedInApi()
    sites.options.staticData = {}

    renderApp('/app/sites')

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Sites' })).toBeNull()
    expect(paths().filter((path) => path.startsWith('/api/admin/sites'))).toEqual([])
  })
})
