import { createRouter } from '@tanstack/react-router'
import { describe, expect, it } from 'vitest'
import { routeTree } from '@/routeTree.gen'
import { canOpen, readPermissionOf } from './area-access'

// Open to everyone by design: the dashboard, the token portals and the sign-in callback. The platform pages (slice 34) sit outside
// the tenant gate and its permissions: their shell checks the platform right instead (`platform-shell.tsx`, AC-34.3).
const openRoutes = ['/', '/apply/$token', '/hs/$token', '/auth/callback', '/platform', '/platform/$tenantId']

describe('AC-31.15 the permission each admin page needs', () => {
  it('has an entry for every admin route of the route tree, so a new route without one fails', () => {
    const router = createRouter({ routeTree })
    const unguarded = Object.keys(router.routesByPath).filter((path) => !openRoutes.includes(path) && readPermissionOf(path) === undefined)

    expect(unguarded).toEqual([])
  })

  it('reads the area from the route id and the menu path alike', () => {
    expect(readPermissionOf('/candidates/$candidateId')).toBe('candidates.read')
    expect(readPermissionOf('/candidates/')).toBe('candidates.read')
    expect(readPermissionOf('/candidates')).toBe('candidates.read')
    expect(readPermissionOf('/members')).toBe('members.read')
    expect(readPermissionOf('/')).toBeUndefined()
    expect(readPermissionOf('__root__')).toBeUndefined()
  })

  it('opens only with the permission, and never outside the tenant gate', () => {
    expect(canOpen(['sites.read'], '/sites/')).toBe(true)
    expect(canOpen(['sites.read'], '/employees/')).toBe(false)
    expect(canOpen(undefined, '/sites/')).toBe(false)
    expect(canOpen([], '/')).toBe(true)
  })
})
