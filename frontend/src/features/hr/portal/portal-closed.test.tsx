import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

describe('the closed application state', () => {
  it('AC-11.6 AC-49.11 shows a neutral closed page with no details and no summary request', async () => {
    const calls = servePortal({ get: () => ({ status: 403, body: { title: 'x', reason: 'closed' } }) })

    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: 'This application is closed' })).toBeTruthy()
    expect(screen.getByText('You can no longer use this link. Please contact HR if you have a question.')).toBeTruthy()
    expect(screen.queryByText(/nothing more to do/)).toBeNull()
    expect(screen.queryByRole('button')).toBeNull()
    expect(screen.queryByText('Ada Lovelace')).toBeNull()
    expect(calls).toHaveLength(1)
  })
})
