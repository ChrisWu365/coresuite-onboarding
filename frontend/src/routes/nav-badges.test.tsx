import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const nav = () => within(screen.getByRole('navigation', { name: 'Main' }))
const badge = (name: string) => nav().getByRole('link', { name: new RegExp(`^${name}`) }).querySelector('[data-slot="nav-count"]')

/** Serves the attention counts through `counts()` and an empty list for everything else. */
function serve(counts: () => { status: number; body?: unknown }) {
  const calls: string[] = []
  mockApi((_method, url) => {
    if (url.pathname.endsWith('/attention-counts')) {
      calls.push(url.pathname)
      return counts()
    }
    return { status: 200, body: [] }
  })
  return calls
}

describe('sidebar count badges', () => {
  it('AC-23.10 shows the counts on Candidates and Email outbox, and none on other items', async () => {
    serve(() => ({ status: 200, body: { candidatesToReview: 3, failedEmails: 12 } }))
    renderApp('/app/sites')

    await waitFor(() => expect(badge('Candidates')?.textContent).toBe('3 waiting'))
    expect(badge('Email outbox')?.textContent).toBe('12 waiting')
    expect(badge('Employees')).toBeNull()
    expect(badge('Sites')).toBeNull()
  })

  it('AC-23.10 shows no badge at 0', async () => {
    const calls = serve(() => ({ status: 200, body: { candidatesToReview: 0, failedEmails: 1 } }))
    renderApp('/app/sites')

    await waitFor(() => expect(badge('Email outbox')).not.toBeNull())
    expect(calls).toHaveLength(1)
    expect(badge('Candidates')).toBeNull()
  })

  it('AC-23.11 shows no badge when the request fails', async () => {
    const calls = serve(() => ({ status: 500 }))
    renderApp('/app/sites')

    await waitFor(() => expect(calls.length).toBeGreaterThan(0))
    await screen.findByRole('heading', { name: 'Sites' })
    expect(badge('Candidates')).toBeNull()
    expect(badge('Email outbox')).toBeNull()
  })

  it('AC-23.10 refetches the counts on every navigation', async () => {
    let waiting = 3
    const calls = serve(() => ({ status: 200, body: { candidatesToReview: waiting, failedEmails: 0 } }))
    renderApp('/app/sites')
    await waitFor(() => expect(badge('Candidates')?.textContent).toBe('3 waiting'))

    waiting = 2
    fireEvent.click(nav().getByRole('link', { name: /^Employees/ }))

    await waitFor(() => expect(badge('Candidates')?.textContent).toBe('2 waiting'))
    expect(calls).toHaveLength(2)
  })
})
