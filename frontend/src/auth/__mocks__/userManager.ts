import { vi } from 'vitest'

// Used by `vi.mock('@/auth/userManager')`: no test outside userManager.test.ts talks to a real UserManager.
export const callbackPath = '/auth/callback'
export const getAccessToken = vi.fn<() => Promise<string | null>>()
export const signIn = vi.fn<() => Promise<void>>()
export const signOut = vi.fn<() => Promise<void>>()
export const userManager = {
  removeUser: vi.fn<() => Promise<void>>(),
  signinCallback: vi.fn<() => Promise<unknown>>(),
}
