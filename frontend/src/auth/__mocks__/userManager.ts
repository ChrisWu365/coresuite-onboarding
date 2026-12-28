import { vi } from 'vitest'

// Used by `vi.mock('@/auth/userManager')`: no test outside userManager.test.ts talks to a real UserManager.
export const callbackPath = '/auth/callback'
export const getAccessToken = vi.fn<() => Promise<string | null>>()
export const signIn = vi.fn<(returnTo?: string) => Promise<void>>()
export const signOut = vi.fn<() => Promise<void>>()
// Standalone mocks: tests assert on these instead of reading methods off `userManager` (unbound-method).
export const removeUser = vi.fn<() => Promise<void>>()
export const signinCallback = vi.fn<() => Promise<unknown>>()
export const userManager = { removeUser, signinCallback }
