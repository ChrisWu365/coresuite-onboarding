import { QueryClient } from '@tanstack/react-query'
import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setupStatusKey } from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import * as saveBlob from '@/features/hr/shared/save-blob'
import { fillQuiz } from '@/test/hs-quiz'
import { mockApi, mockUnansweredApi, renderApp } from '@/test/render-app'
import { hsDetailOf, quizOf } from './hs-document-fixtures'

vi.mock('@/auth/userManager')

afterEach(() => vi.restoreAllMocks())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

function serve(detail: () => Reply, post: (path: string) => Reply = () => ({ status: 200, body: hsDetailOf().document })) {
  const calls: { method: string; path: string; body: unknown }[] = []
  mockApi((method, url, body) => {
    calls.push({ method, path: url.pathname, body })
    if (url.pathname.endsWith('/content')) return { status: 200, body: {} }
    return method === 'GET' ? detail() : post(url.pathname)
  })
  return calls
}

describe('AC-05.2 H&S document detail and version history', () => {
  it('shows title, description, mandatory flag, status and the versions newest first', async () => {
    serve(() => ({ status: 200, body: hsDetailOf() }))
    renderApp('/app/hs-documents/h-1')

    expect(await screen.findByRole('heading', { name: 'Fire safety' })).toBeTruthy()
    expect(screen.getByText('Evacuation routes and drills.')).toBeTruthy()
    expect(screen.getByText('Active').className).toContain('bg-success-soft')
    const rows = within(screen.getByRole('region', { name: 'Version history' })).getAllByRole('row')
    expect(rows.map((row) => row.textContent?.slice(0, 2))).toEqual(['Ve', 'v2', 'v1'])
    expect(screen.getByText('3 Dec 2026, 2:00 pm')).toBeTruthy()
  })

  it('AC-15.9 / AC-15.10 shows the source chip of each version', async () => {
    const base = hsDetailOf()
    const [v2, v1] = base.versions
    serve(() => ({ status: 200, body: { ...base, versions: [{ ...v2!, sourceFormat: 'Word', quiz: quizOf() }, v1!] } }))
    renderApp('/app/hs-documents/h-1')

    const history = within(await screen.findByRole('region', { name: 'Version history' }))
    expect(history.getByText('Word')).toBeTruthy()
    expect(history.getByText('PDF')).toBeTruthy()
    expect(within(screen.getByRole('region', { name: 'Quiz' })).getByText('1. Question 1?')).toBeTruthy()
    expect(history.getAllByText('No quiz')).toHaveLength(1)
  })

  it('AC-15.8 publishes from a copy of the current version quiz', async () => {
    const base = hsDetailOf()
    serve(() => ({ status: 200, body: { ...base, versions: [{ ...base.versions[0]!, quiz: quizOf() }, base.versions[1]!] } }))
    renderApp('/app/hs-documents/h-1')

    fireEvent.click(await screen.findByRole('button', { name: 'Publish new version' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Publish new version' }))
    expect(dialog.getByLabelText<HTMLInputElement>('Question 1 text').value).toBe('Question 1?')
  })

  it('shows "No" for a non-mandatory document', async () => {
    serve(() => ({ status: 200, body: hsDetailOf({ isMandatory: false }) }))
    renderApp('/app/hs-documents/h-1')

    expect((await screen.findByText('Mandatory')).parentElement?.textContent).toBe('MandatoryNo')
  })

  it('shows a loading state', async () => {
    mockUnansweredApi()
    renderApp('/app/hs-documents/h-1')

    expect((await screen.findAllByText('Loading…')).length).toBeGreaterThan(0)
  })

  it('shows an error with Retry that loads the document again', async () => {
    let fail = true
    serve(() => (fail ? { status: 500, body: { title: 'x' } } : { status: 200, body: hsDetailOf() }))
    renderApp('/app/hs-documents/h-1')

    expect((await screen.findByRole('alert')).textContent).toBe('Could not load the H&S document.')
    fail = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('heading', { name: 'Fire safety' })).toBeTruthy()
  })

  it('shows "not found" without Retry on 404', async () => {
    serve(() => ({ status: 404, body: { title: 'Not found' } }))
    renderApp('/app/hs-documents/missing')

    expect((await screen.findByRole('alert')).textContent).toBe('H&S document not found')
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
  })
})

describe('AC-05.2 download any version', () => {
  it('downloads each version through the admin content endpoint', async () => {
    const save = vi.spyOn(saveBlob, 'saveBlob').mockImplementation(() => undefined)
    const calls = serve(() => ({ status: 200, body: hsDetailOf() }))
    renderApp('/app/hs-documents/h-1')

    fireEvent.click(await screen.findByRole('button', { name: 'Download version 1' }))
    await waitFor(() => expect(save).toHaveBeenCalledTimes(1))

    expect(calls.filter((c) => c.path.endsWith('/content')).map((c) => c.path)).toEqual(['/api/admin/documents/d-1/content'])
    expect(save.mock.calls[0]![1]).toBe('fire-v1.pdf')
  })

  it('shows an error when the download fails', async () => {
    mockApi((_method, url) =>
      url.pathname.endsWith('/content') ? { status: 500, body: { title: 'x' } } : { status: 200, body: hsDetailOf() },
    )
    renderApp('/app/hs-documents/h-1')

    fireEvent.click(await screen.findByRole('button', { name: 'Download version 2' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Could not download fire-v2.pdf. Please try again.')
  })
})

describe('AC-05.19 deactivate and reactivate', () => {
  it('deactivates, then shows Reactivate and hides Publish new version', async () => {
    let active = true
    const calls = serve(
      () => ({ status: 200, body: hsDetailOf({ isActive: active }) }),
      () => {
        active = false
        return { status: 200, body: hsDetailOf({ isActive: false }).document }
      },
    )
    renderApp('/app/hs-documents/h-1')
    expect(await screen.findByRole('button', { name: 'Publish new version' })).toBeTruthy()

    const invalidated = vi.spyOn(QueryClient.prototype, 'invalidateQueries')

    fireEvent.click(screen.getByRole('button', { name: 'Deactivate' }))
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Deactivate' }))

    expect(await screen.findByRole('button', { name: 'Reactivate' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Publish new version' })).toBeNull()
    expect(screen.getByText('Inactive').className).toContain('bg-neutral-soft')
    expect(calls.find((c) => c.method === 'POST')).toMatchObject({ path: '/api/admin/hs-documents/h-1/active', body: { isActive: false } })
    // AC-48.4: the set-up card is worked out again.
    expect(invalidated).toHaveBeenCalledWith({ queryKey: setupStatusKey })
  })

  it('reactivates an inactive document', async () => {
    let active = false
    const calls = serve(
      () => ({ status: 200, body: hsDetailOf({ isActive: active }) }),
      () => {
        active = true
        return { status: 200, body: hsDetailOf().document }
      },
    )
    renderApp('/app/hs-documents/h-1')

    fireEvent.click(await screen.findByRole('button', { name: 'Reactivate' }))

    expect(await screen.findByRole('button', { name: 'Publish new version' })).toBeTruthy()
    expect(calls.find((c) => c.method === 'POST')).toMatchObject({ body: { isActive: true } })
  })

  it('shows the failure when the status change is refused', async () => {
    serve(
      () => ({ status: 200, body: hsDetailOf() }),
      () => ({ status: 404, body: { title: 'Not found' } }),
    )
    renderApp('/app/hs-documents/h-1')

    fireEvent.click(await screen.findByRole('button', { name: 'Deactivate' }))
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Deactivate' }))

    expect((await screen.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
  })
})

describe('AC-05.2 publish from the detail page', () => {
  it('opens the sheet for the next version and shows the new version after publishing', async () => {
    let published = false
    serve(
      () => ({ status: 200, body: published ? { ...hsDetailOf({ currentVersion: 3 }), versions: [{ ...hsDetailOf().versions[0]!, version: 3 }, ...hsDetailOf().versions] } : hsDetailOf() }),
      () => {
        published = true
        return { status: 200, body: hsDetailOf({ currentVersion: 3 }).document }
      },
    )
    renderApp('/app/hs-documents/h-1')
    fireEvent.click(await screen.findByRole('button', { name: 'Publish new version' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Publish new version' }))
    expect(dialog.getByText(/This becomes version 3/)).toBeTruthy()
    const file = new File(['%PDF-1.4'], 'fire-v3.pdf', { type: 'application/pdf' })
    fireEvent.change(dialog.getByLabelText('File (PDF or Word)'), { target: { files: [file] } })
    fillQuiz(dialog)
    fireEvent.click(dialog.getByRole('button', { name: 'Publish' }))

    expect(await within(await screen.findByRole('region', { name: 'Version history' })).findByText('v3')).toBeTruthy()
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })
})

describe('AC-05.18 counts and Assign on the detail page', () => {
  it('shows the counts and enables Assign while active', async () => {
    serve(() => ({ status: 200, body: hsDetailOf({ pendingCount: 4, acknowledgedCount: 9 }) }))
    renderApp('/app/hs-documents/h-1')

    expect((await screen.findByText('Pending')).nextElementSibling?.textContent).toBe('4')
    expect(screen.getByText('Acknowledged').nextElementSibling?.textContent).toBe('9')
    expect(screen.getByRole('button', { name: 'Assign' }).hasAttribute('disabled')).toBe(false)
  })

  it('disables Assign while the document is inactive (AC-05.19)', async () => {
    serve(() => ({ status: 200, body: hsDetailOf({ isActive: false }) }))
    renderApp('/app/hs-documents/h-1')

    expect((await screen.findByRole('button', { name: 'Assign' })).hasAttribute('disabled')).toBe(true)
  })

  it('opens the assign dialog', async () => {
    serve(() => ({ status: 200, body: hsDetailOf() }))
    renderApp('/app/hs-documents/h-1')
    fireEvent.click(await screen.findByRole('button', { name: 'Assign' }))

    expect(await screen.findByRole('dialog', { name: 'Assign H&S document' })).toBeTruthy()
  })
})
