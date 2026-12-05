import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'
import * as saveBlob from '@/features/hr/shared/save-blob'
import { contractOf, signedDocument } from './contract-fixtures'
import type { Contract } from './contracts-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})
afterEach(() => vi.restoreAllMocks())

const contractsPath = `/api/admin/employees/${detailId}/contracts`

/** Serves the employee page and its contracts list (`list` is read on every GET, so tests can change it). */
function serve(list: () => { status: number; body?: unknown }, post?: (path: string) => { status: number; body?: unknown }) {
  const calls: { method: string; path: string; body: unknown }[] = []
  mockApi((method, url, body) => {
    calls.push({ method, path: url.pathname, body })
    if (url.pathname === contractsPath && method === 'GET') return list()
    if (method === 'POST') return post?.(url.pathname) ?? { status: 200, body: {} }
    if (url.pathname.endsWith('/content')) return { status: 200, body: {} }
    return { status: 200, body: employeeDetailOf() }
  })
  return calls
}

async function open() {
  renderApp(`/employees/${detailId}`)
  return within(await screen.findByRole('region', { name: 'Contracts' }))
}

describe('AC-04.16 contracts section on the employee page', () => {
  it('shows a loading state while the contracts load', async () => {
    serve(() => ({ status: 200, body: [] }))
    const section = await open()
    expect(section.getByText('Loading contracts…')).toBeTruthy()
    await section.findByText('No contracts yet.')
  })

  it('shows the empty state "No contracts yet."', async () => {
    serve(() => ({ status: 200, body: [] }))
    const section = await open()
    expect(await section.findByText('No contracts yet.')).toBeTruthy()
  })

  it('shows an error with Retry and loads the list on retry', async () => {
    let failing = true
    serve(() => (failing ? { status: 500, body: { title: 'x' } } : { status: 200, body: [contractOf()] }))
    const section = await open()
    expect((await section.findByRole('alert')).textContent).toBe('Could not load the contracts.')

    failing = false
    fireEvent.click(section.getByRole('button', { name: 'Retry' }))
    expect(await section.findByRole('row', { name: /Employment agreement/ })).toBeTruthy()
  })

  it('shows title, status, sent and signed dates in Pacific/Auckland and download links', async () => {
    // 2026-12-05 23:30 UTC is 6 Dec 12:30 pm in Auckland (NZDT, UTC+13).
    serve(() => ({
      status: 200,
      body: [
        contractOf({
          status: 'Signed',
          sentAt: '2026-12-05T23:30:00Z',
          signedAt: '2026-12-05T23:45:00Z',
          signedDocument,
        }),
      ],
    }))
    const section = await open()

    const row = within(await section.findByRole('row', { name: /Employment agreement/ }))
    expect(row.getByText('Signed').className).toContain('bg-emerald-50')
    expect(row.getByText('6 Dec 2026, 12:30 pm')).toBeTruthy()
    expect(row.getByText('6 Dec 2026, 12:45 pm')).toBeTruthy()
    expect(row.getByRole('button', { name: 'Download unsigned PDF of Employment agreement' })).toBeTruthy()
    expect(row.getByRole('button', { name: 'Download signed PDF of Employment agreement' })).toBeTruthy()
    expect(row.queryByRole('button', { name: /^Cancel/ })).toBeNull()
  })

  it.each([
    ['ReadyToSend', 'Ready to send'],
    ['Sent', 'Sent'],
    ['Cancelled', 'Cancelled'],
    ['Expired', 'Expired'],
    ['Draft', 'Draft'],
  ] as const)('shows %s as "%s"', async (status, label) => {
    serve(() => ({ status: 200, body: [contractOf({ status })] }))
    const section = await open()
    const row = await section.findByRole('row', { name: /Employment agreement/ })
    expect(within(row).getByText(label)).toBeTruthy()
  })
})

describe('AC-04.4 several contracts', () => {
  it('lists them in the order the API returns them (newest first)', async () => {
    serve(() => ({
      status: 200,
      body: [contractOf({ id: 'c-2', title: 'Renewal 2026' }), contractOf({ id: 'c-1', title: 'Original 2025' })],
    }))
    const section = await open()
    await section.findByRole('row', { name: /Renewal 2026/ })
    expect(section.getAllByRole('row').map((row) => row.textContent?.slice(0, 8))).toEqual(['TitleSta', 'Renewal ', 'Original'])
  })
})

describe('AC-04.17 download through the authenticated API', () => {
  it('downloads the unsigned and the signed PDF through the admin content endpoint', async () => {
    const save = vi.spyOn(saveBlob, 'saveBlob').mockImplementation(() => undefined)
    const calls = serve(() => ({ status: 200, body: [contractOf({ status: 'Cancelled', signedDocument })] }))
    const section = await open()

    fireEvent.click(await section.findByRole('button', { name: 'Download unsigned PDF of Employment agreement' }))
    await waitFor(() => expect(save).toHaveBeenCalledTimes(1))
    fireEvent.click(section.getByRole('button', { name: 'Download signed PDF of Employment agreement' }))
    await waitFor(() => expect(save).toHaveBeenCalledTimes(2))

    expect(calls.filter((c) => c.path.endsWith('/content')).map((c) => c.path)).toEqual([
      '/api/admin/documents/d-1/content',
      '/api/admin/documents/d-2/content',
    ])
    expect(save.mock.calls.map((call) => call[1])).toEqual(['agreement.pdf', 'agreement-signed.pdf'])
  })

  it('shows an error when the download fails', async () => {
    mockApi((_method, url) => {
      if (url.pathname === contractsPath) return { status: 200, body: [contractOf()] }
      if (url.pathname.endsWith('/content')) return { status: 500, body: { title: 'x' } }
      return { status: 200, body: employeeDetailOf() }
    })
    const section = await open()

    fireEvent.click(await section.findByRole('button', { name: 'Download unsigned PDF of Employment agreement' }))

    expect((await section.findByRole('alert')).textContent).toBe('Could not download agreement.pdf. Please try again.')
  })
})

describe('AC-04.14 cancel', () => {
  const cancellable: Contract = contractOf({ status: 'Sent', employeeId: detailId })

  it('offers Cancel only for ReadyToSend and Sent contracts', async () => {
    serve(() => ({
      status: 200,
      body: [
        contractOf({ id: 'a', title: 'A', status: 'ReadyToSend' }),
        contractOf({ id: 'b', title: 'B', status: 'Sent' }),
        contractOf({ id: 'c', title: 'C', status: 'Cancelled' }),
        contractOf({ id: 'd', title: 'D', status: 'Expired' }),
        contractOf({ id: 'e', title: 'E', status: 'Signed', signedDocument }),
      ],
    }))
    const section = await open()
    await section.findByRole('row', { name: /^A/ })
    expect(section.getAllByRole('button', { name: /^Cancel / }).map((b) => b.getAttribute('aria-label'))).toEqual(['Cancel A', 'Cancel B'])
  })

  it('asks for confirmation, cancels, and shows the contract as cancelled with downloads kept', async () => {
    let contract = cancellable
    const calls = serve(
      () => ({ status: 200, body: [contract] }),
      () => {
        contract = { ...contract, status: 'Cancelled' }
        return { status: 200, body: contract }
      },
    )
    const section = await open()

    fireEvent.click(await section.findByRole('button', { name: 'Cancel Employment agreement' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Cancel contract' }))
    expect(calls.some((c) => c.method === 'POST')).toBe(false)
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel contract' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(await section.findByText('Cancelled')).toBeTruthy()
    expect(calls.find((c) => c.method === 'POST')?.path).toBe('/api/admin/contracts/c-1/cancel')
    expect(section.queryByRole('button', { name: /^Cancel / })).toBeNull()
    expect(section.getByRole('button', { name: 'Download unsigned PDF of Employment agreement' })).toBeTruthy()
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  it('keeps the contract when the confirm step is dismissed', async () => {
    const calls = serve(() => ({ status: 200, body: [cancellable] }))
    const section = await open()

    fireEvent.click(await section.findByRole('button', { name: 'Cancel Employment agreement' }))
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Keep contract' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(calls.some((c) => c.method === 'POST')).toBe(false)
  })
})

describe('AC-04.6 send', () => {
  it('offers Send only for ReadyToSend contracts', async () => {
    serve(() => ({
      status: 200,
      body: [
        contractOf({ id: 'a', title: 'A', status: 'ReadyToSend' }),
        contractOf({ id: 'b', title: 'B', status: 'Sent' }),
        contractOf({ id: 'c', title: 'C', status: 'Cancelled' }),
        contractOf({ id: 'd', title: 'D', status: 'Expired' }),
        contractOf({ id: 'e', title: 'E', status: 'Signed', signedDocument }),
      ],
    }))
    const section = await open()
    await section.findByRole('row', { name: /^A/ })
    expect(section.getAllByRole('button', { name: /^Send / }).map((b) => b.getAttribute('aria-label'))).toEqual(['Send A'])
  })

  it('sends from the row, closes the dialog and shows the contract as sent', async () => {
    let contract = contractOf({ employeeId: detailId })
    const calls = serve(
      () => ({ status: 200, body: [contract] }),
      () => {
        contract = { ...contract, status: 'Sent', sentAt: '2026-12-05T00:00:00Z' }
        return { status: 200, body: contract }
      },
    )
    const section = await open()

    fireEvent.click(await section.findByRole('button', { name: 'Send Employment agreement' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Send contract' }))
    fireEvent.click(dialog.getByRole('button', { name: 'Send' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    // "Sent" is also the column header, so the badge makes it two.
    await waitFor(() => expect(section.getAllByText('Sent')).toHaveLength(2))
    expect(calls.find((c) => c.method === 'POST')?.path).toBe('/api/admin/contracts/c-1/send')
    expect(section.queryByRole('button', { name: /^Send / })).toBeNull()
  })
})
