import { fireEvent, screen, within } from '@testing-library/react'
import type { Site } from '@/features/hr/sites/sites-api'
import { mockApi } from './render-app'

export const depot: Site = {
  id: '11111111-1111-4111-8111-111111111111',
  name: 'Auckland Depot',
  address: '1 Queen Street, Auckland',
  isActive: true,
  createdAt: '2026-12-01T00:00:00Z',
  updatedAt: '2026-12-02T23:30:00Z',
}
export const yard: Site = {
  id: '22222222-2222-4222-8222-222222222222',
  name: 'Old Yard',
  address: '',
  isActive: false,
  createdAt: '2026-11-01T00:00:00Z',
  updatedAt: '2026-11-02T00:00:00Z',
}

type Call = { method: string; path: string; query: string; body: unknown }
type Reply = { status: number; body?: unknown }

/** Serves the list like the real API (inactive only on request); `write` answers POST and PUT. */
export function serve(sites: Site[], write: (call: Call) => Reply = () => ({ status: 500 })) {
  const calls: Call[] = []
  mockApi((method, url, body) => {
    const call = { method, path: url.pathname, query: url.search, body }
    calls.push(call)
    if (method !== 'GET') return write(call)
    const includeInactive = url.searchParams.get('includeInactive') === 'true'
    return { status: 200, body: sites.filter((site) => includeInactive || site.isActive) }
  })
  return { calls, writes: () => calls.filter((call) => call.method !== 'GET') }
}

export function rowOf(name: string) {
  return within(screen.getByRole('row', { name: new RegExp(name) }))
}

export async function openNewSite() {
  fireEvent.click(await within(await screen.findByRole('banner')).findByRole('button', { name: 'New site' }))
  return within(await screen.findByRole('dialog', { name: 'New site' }))
}
