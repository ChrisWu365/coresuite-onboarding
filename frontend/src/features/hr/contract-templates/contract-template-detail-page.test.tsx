import { QueryClient } from '@tanstack/react-query'
import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setupStatusKey } from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import * as saveBlob from '@/features/hr/shared/save-blob'
import { mockApi, mockUnansweredApi, renderApp } from '@/test/render-app'
import { templateDetailOf } from './contract-template-fixtures'

vi.mock('@/auth/userManager')

afterEach(() => vi.restoreAllMocks())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

function serve(detail: () => Reply, post: () => Reply = () => ({ status: 200, body: templateDetailOf().template })) {
  const calls: { method: string; path: string; body: unknown }[] = []
  mockApi((method, url, body) => {
    calls.push({ method, path: url.pathname, body })
    if (url.pathname.endsWith('/content')) return { status: 200, body: {} }
    return method === 'GET' ? detail() : post()
  })
  return calls
}

describe('AC-12.12 contract template detail', () => {
  it('AC-12.12 shows title, status and the versions newest first with file, NZ publish time, publisher and the Latest badge', async () => {
    serve(() => ({ status: 200, body: templateDetailOf() }))
    renderApp('/app/contracts/ct-1')

    expect(await screen.findByRole('heading', { name: 'Casual employment agreement' })).toBeTruthy()
    expect(screen.getByText('Active').className).toContain('bg-success-soft')
    const rows = within(screen.getByRole('region', { name: 'Version history' })).getAllByRole('row')
    expect(rows.map((row) => row.textContent?.slice(0, 2))).toEqual(['Ve', 'v2', 'v1'])
    const latest = within(rows[1]!)
    expect(latest.getByText('Latest')).toBeTruthy()
    expect(latest.getByText('agreement-v2.docx')).toBeTruthy()
    expect(latest.getByText('3 Dec 2026, 2:00 pm')).toBeTruthy()
    expect(latest.getByText('admin@example.com')).toBeTruthy()
    expect(within(rows[2]!).queryByText('Latest')).toBeNull()
  })

  it('AC-24.2 shows the version count, the Latest tag, the header actions and the upload rules', async () => {
    serve(() => ({ status: 200, body: templateDetailOf() }))
    renderApp('/app/contracts/ct-1')

    const history = within(await screen.findByRole('region', { name: 'Version history' }))
    expect(history.getByText('2 versions')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Deactivate' }).getAttribute('data-variant')).toBe('secondary')
    expect(screen.getByRole('button', { name: 'Upload new version' }).getAttribute('data-variant')).toBe('primary')
    expect(screen.getByText('Uploading a new version')).toBeTruthy()
  })

  it('AC-24.2 says an inactive template accepts no new version instead of offering the upload', async () => {
    serve(() => ({ status: 200, body: templateDetailOf({ isActive: false }) }))
    renderApp('/app/contracts/ct-1')

    expect(await screen.findByText('This template accepts no new version')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Reactivate' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Upload new version' })).toBeNull()
  })

  it('AC-12.12 shows a loading state', async () => {
    mockUnansweredApi()
    renderApp('/app/contracts/ct-1')

    expect((await screen.findAllByText('Loading…')).length).toBeGreaterThan(0)
  })

  it('AC-12.12 shows an error with Retry that loads the template again', async () => {
    let fail = true
    serve(() => (fail ? { status: 500, body: { title: 'x' } } : { status: 200, body: templateDetailOf() }))
    renderApp('/app/contracts/ct-1')

    expect((await screen.findByRole('alert')).textContent).toBe('Could not load the contract template.')
    fail = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('heading', { name: 'Casual employment agreement' })).toBeTruthy()
  })

  it('AC-12.16 shows "not found" without Retry on 404', async () => {
    serve(() => ({ status: 404, body: { title: 'Not found' } }))
    renderApp('/app/contracts/missing')

    expect((await screen.findByRole('alert')).textContent).toBe('Contract template not found')
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
  })

  it('AC-12.12 downloads the original .docx of a version through the document content endpoint', async () => {
    const save = vi.spyOn(saveBlob, 'saveBlob').mockImplementation(() => undefined)
    const calls = serve(() => ({ status: 200, body: templateDetailOf() }))
    renderApp('/app/contracts/ct-1')

    fireEvent.click(await screen.findByRole('button', { name: 'Download version 1' }))
    await waitFor(() => expect(save).toHaveBeenCalledTimes(1))

    expect(calls.filter((c) => c.path.endsWith('/content')).map((c) => c.path)).toEqual(['/api/admin/documents/d-1/content'])
    expect(save.mock.calls[0]![1]).toBe('agreement-v1.docx')
  })

  it('AC-12.12 shows an error when the download fails', async () => {
    mockApi((_method, url) =>
      url.pathname.endsWith('/content') ? { status: 500, body: { title: 'x' } } : { status: 200, body: templateDetailOf() },
    )
    renderApp('/app/contracts/ct-1')

    fireEvent.click(await screen.findByRole('button', { name: 'Download version 2' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Could not download agreement-v2.docx. Please try again.')
  })
})

describe('AC-12.13 deactivate and reactivate', () => {
  it('AC-12.13 deactivates, then shows Reactivate and hides Upload new version', async () => {
    let active = true
    const calls = serve(
      () => ({ status: 200, body: templateDetailOf({ isActive: active }) }),
      () => {
        active = false
        return { status: 200, body: templateDetailOf({ isActive: false }).template }
      },
    )
    renderApp('/app/contracts/ct-1')
    expect(await screen.findByRole('button', { name: 'Upload new version' })).toBeTruthy()

    const invalidated = vi.spyOn(QueryClient.prototype, 'invalidateQueries')

    fireEvent.click(screen.getByRole('button', { name: 'Deactivate' }))
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Deactivate' }))

    expect(await screen.findByRole('button', { name: 'Reactivate' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Upload new version' })).toBeNull()
    expect(screen.getByText('Inactive').className).toContain('bg-neutral-soft')
    expect(calls.find((c) => c.method === 'POST')).toMatchObject({ path: '/api/admin/contract-templates/ct-1/active', body: { isActive: false } })
    // AC-48.4: the set-up card is worked out again.
    expect(invalidated).toHaveBeenCalledWith({ queryKey: setupStatusKey })
  })

  it('AC-12.13 reactivates an inactive template', async () => {
    let active = false
    const calls = serve(
      () => ({ status: 200, body: templateDetailOf({ isActive: active }) }),
      () => {
        active = true
        return { status: 200, body: templateDetailOf().template }
      },
    )
    renderApp('/app/contracts/ct-1')

    fireEvent.click(await screen.findByRole('button', { name: 'Reactivate' }))

    expect(await screen.findByRole('button', { name: 'Upload new version' })).toBeTruthy()
    expect(calls.find((c) => c.method === 'POST')).toMatchObject({ body: { isActive: true } })
  })

  it('AC-12.13 shows the server message when the toggle fails', async () => {
    serve(() => ({ status: 200, body: templateDetailOf() }), () => ({ status: 404, body: { title: 'Not found', errors: { status: ['Template not found.'] } } }))
    renderApp('/app/contracts/ct-1')

    fireEvent.click(await screen.findByRole('button', { name: 'Deactivate' }))
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Deactivate' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Template not found.')
  })
})
