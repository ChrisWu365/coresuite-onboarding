import { fireEvent, screen, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'
import { sensitiveReply } from '@/test/sensitive'
import { acknowledgementOf } from './hs-document-fixtures'

vi.mock('@/auth/userManager')

afterEach(() => vi.restoreAllMocks())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

async function open(list: () => Reply) {
  mockApi((method, url, body) => {
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    if (url.pathname === `/api/admin/employees/${detailId}/hs-acknowledgements`) return list()
    // The contracts card and the page's outstanding alert read a list.
    return url.pathname.endsWith('/contracts') ? { status: 200, body: [] } : { status: 200, body: employeeDetailOf() }
  })
  renderApp(`/app/employees/${detailId}`)
  return within(await screen.findByRole('region', { name: 'H&S documents' }))
}

describe('AC-05.17 H&S section on the employee page', () => {
  it('shows every row with status badge and Auckland dates, an empty cell for no acknowledgement', async () => {
    const section = await open(() => ({
      status: 200,
      body: [
        acknowledgementOf({ id: 'a-2', version: 2, status: 'Acknowledged', acknowledgedAt: '2026-12-06T01:00:00Z' }),
        acknowledgementOf({ id: 'a-1', version: 1, isSuperseded: true }),
        acknowledgementOf({ id: 'a-3', title: 'Manual handling', version: 1 }),
      ],
    }))

    const acknowledged = within(await section.findByRole('row', { name: /v2/ }))
    expect(acknowledged.getByText('Acknowledged').className).toContain('bg-success-soft')
    expect(acknowledged.getByText('6 Dec 2026, 12:30 pm')).toBeTruthy()
    expect(acknowledged.getByText('6 Dec 2026, 2:00 pm')).toBeTruthy()
    const superseded = within(section.getByRole('row', { name: /Fire safety v1/ }))
    expect(superseded.getByText('Superseded')).toBeTruthy()
    expect(superseded.getByText('—')).toBeTruthy()
    const pending = within(section.getByRole('row', { name: /Manual handling/ }))
    expect(pending.getByText('Pending').className).toContain('bg-warning-soft')
  })

  it('shows "No H&S documents assigned." when there are no rows', async () => {
    const section = await open(() => ({ status: 200, body: [] }))
    expect(await section.findByText('No H&S documents assigned.')).toBeTruthy()
  })
})

describe('AC-05.20 load states', () => {
  it('shows a loading state, then an error with Retry that reloads', async () => {
    let failing = true
    const section = await open(() => (failing ? { status: 500, body: { title: 'x' } } : { status: 200, body: [acknowledgementOf()] }))
    expect(section.getByText('Loading H&S documents…')).toBeTruthy()
    expect((await section.findByRole('alert')).textContent).toBe('Could not load the H&S documents.')

    failing = false
    fireEvent.click(section.getByRole('button', { name: 'Retry' }))
    expect(await section.findByRole('row', { name: /Fire safety/ })).toBeTruthy()
  })
})
