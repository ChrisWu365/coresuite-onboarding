import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import type { HsPortal } from './hs-portal-api'

vi.mock('@/auth/userManager')

const token = 'hs-tok_123'

function serve(status: number, body: unknown) {
  vi.mocked(fetch).mockImplementation(() =>
    Promise.resolve(new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })),
  )
}

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const portal: HsPortal = {
  firstName: 'Ada',
  expiresAt: '2026-12-13T00:00:00Z',
  items: [
    { id: 'a-1', title: 'Fire safety', description: null, version: 2, status: 'Pending', assignedAt: '2026-12-05T23:30:00Z', acknowledgedAt: null },
    { id: 'a-2', title: 'Manual handling', description: null, version: 1, status: 'Acknowledged', assignedAt: '2026-12-05T23:30:00Z', acknowledgedAt: '2026-12-06T01:00:00Z' },
  ],
}

describe('AC-25.13 the H&S portal', () => {
  it('puts the greeting outside a card, then one card per document with a status badge and full-width buttons', async () => {
    serve(200, portal)
    renderApp(`/hs/${token}`)

    const heading = await screen.findByRole('heading', { level: 1, name: 'Hello Ada' })

    expect(heading.closest('section')).toBeNull()
    expect(screen.getByRole('banner')).toBeTruthy()
    const pending = within(screen.getByRole('heading', { name: 'Fire safety v2' }).closest('section')!)
    expect(pending.getByText('Pending').closest('[data-slot="badge"]')!.getAttribute('data-tone')).toBe('warning')
    expect(pending.getByRole('button', { name: 'Download PDF' }).className).toContain('h-12')
    expect(pending.getByRole('button', { name: 'I have read and acknowledge' }).className).toContain('w-full')
    const done = within(screen.getByRole('heading', { name: 'Manual handling v1' }).closest('section')!)
    expect(done.getByText('Acknowledged').closest('[data-slot="badge"]')!.getAttribute('data-tone')).toBe('success')
  })

  it('AC-25.11 shows an expired, not valid or no-longer-active link as one state card with a tone icon', async () => {
    serve(403, { title: 'x', reason: 'expired' })
    renderApp(`/hs/${token}`)

    expect(await screen.findByRole('heading', { name: 'This link has expired, ask HR for a new one' })).toBeTruthy()
    expect(document.body.querySelector('[data-tone="warning"]')).toBeTruthy()
  })
})
