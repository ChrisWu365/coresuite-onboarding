import { act, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { pressShortcut, serveSearch } from '@/test/search'

vi.mock('@/auth/userManager')

// The box's chunk arrives only when the test says so.
const chunk = vi.hoisted(() => {
  let arrive = () => {}
  const arrived = new Promise<void>((resolve) => {
    arrive = resolve
  })
  return { arrived, arrive: () => arrive(), asked: vi.fn() }
})
vi.mock('./search-dialog', async (original) => {
  chunk.asked()
  await chunk.arrived
  return original()
})

beforeEach(() => vi.mocked(getAccessToken).mockResolvedValue('token-123'))

const settle = () => act(() => new Promise<void>((resolve) => setTimeout(resolve, 100)))

describe('an opening that waits for its chunk', () => {
  it('is fetched in the background, and an opening that still waits is dropped when the page changes meanwhile', async () => {
    serveSearch()
    const router = renderApp('/app/sites')
    await screen.findByRole('heading', { level: 1, name: 'Sites' })
    // Asked for before any opening, so that nothing typed after the first one is lost.
    await waitFor(() => expect(chunk.asked).toHaveBeenCalled())
    pressShortcut()

    await act(() => router.navigate({ to: '/app/employees' }))
    await act(() => Promise.resolve(chunk.arrive()))
    await settle()

    expect(router.state.location.pathname).toBe('/app/employees')
    expect(screen.queryByRole('dialog', { name: 'Search' })).toBeNull()
  })
})
