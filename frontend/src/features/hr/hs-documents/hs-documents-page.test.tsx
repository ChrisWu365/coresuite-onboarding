import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, mockUnansweredApi, renderApp } from '@/test/render-app'
import { hsDocumentOf } from './hs-document-fixtures'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('AC-05.18 H&S document list', () => {
  it('lists title, current version, mandatory and active status, linking to the detail page', async () => {
    mockApi(() => ({
      status: 200,
      body: [hsDocumentOf(), hsDocumentOf({ id: 'h-2', title: 'Manual handling', currentVersion: 1, isMandatory: false, isActive: false })],
    }))
    renderApp('/app/hs-documents')

    const fire = within(await screen.findByRole('row', { name: /Fire safety/ }))
    expect(fire.getByText('v2')).toBeTruthy()
    expect(fire.getByText('Yes')).toBeTruthy()
    expect(fire.getByText('Active').className).toContain('bg-success-soft')
    expect(fire.getByRole('link', { name: 'Fire safety' }).getAttribute('href')).toBe('/app/hs-documents/h-1')
    const manual = within(screen.getByRole('row', { name: /Manual handling/ }))
    expect(manual.getByText('No')).toBeTruthy()
    expect(manual.getByText('Inactive').className).toContain('bg-neutral-soft')
  })

  it('shows the pending and acknowledged counts of the current version (AC-05.18)', async () => {
    mockApi(() => ({ status: 200, body: [hsDocumentOf({ pendingCount: 7, acknowledgedCount: 12 })] }))
    renderApp('/app/hs-documents')

    const row = within(await screen.findByRole('row', { name: /Fire safety/ }))
    expect(screen.getByRole('columnheader', { name: 'Pending' })).toBeTruthy()
    expect(screen.getByRole('columnheader', { name: 'Acknowledged' })).toBeTruthy()
    expect(row.getByText('7')).toBeTruthy()
    expect(row.getByText('12')).toBeTruthy()
  })

  it('AC-24.4 right-aligns the counts and shows a pending count above 0 in the warning colour', async () => {
    mockApi(() => ({
      status: 200,
      body: [hsDocumentOf({ pendingCount: 7, acknowledgedCount: 12 }), hsDocumentOf({ id: 'h-2', title: 'Manual handling', pendingCount: 0, acknowledgedCount: 3 })],
    }))
    renderApp('/app/hs-documents')

    const busy = within(await screen.findByRole('row', { name: /Fire safety/ }))
    expect(busy.getByText('7').className).toContain('text-warning')
    expect(busy.getByText('7').className).toContain('text-right')
    expect(busy.getByText('12').className).toContain('tabular-nums')
    expect(within(screen.getByRole('row', { name: /Manual handling/ })).getByText('0').className).not.toContain('text-warning')
    expect(screen.getByRole('columnheader', { name: 'Pending' }).className).toContain('text-right')
  })

  it('shows a loading state while the list loads', async () => {
    mockUnansweredApi()
    renderApp('/app/hs-documents')

    expect(await screen.findByText('Loading H&S documents…')).toBeTruthy()
  })

  it('shows the empty state', async () => {
    mockApi(() => ({ status: 200, body: [] }))
    renderApp('/app/hs-documents')

    expect(await screen.findByText('No H&S documents yet.')).toBeTruthy()
  })

  it('shows an error with Retry that loads the list again', async () => {
    let fail = true
    mockApi(() => (fail ? { status: 500, body: { title: 'x' } } : { status: 200, body: [hsDocumentOf()] }))
    renderApp('/app/hs-documents')

    expect((await screen.findByRole('alert')).textContent).toBe('Could not load the H&S documents.')
    fail = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText('Fire safety')).toBeTruthy()
  })

  it('AC-24.6 opens the upload sheet from the header action', async () => {
    mockApi(() => ({ status: 200, body: [] }))
    renderApp('/app/hs-documents')

    fireEvent.click(await screen.findByRole('button', { name: 'Upload H&S document' }))

    expect(await screen.findByRole('dialog', { name: 'Upload H&S document' })).toBeTruthy()
  })
})

describe('AC-20.8 sample document', () => {
  it('AC-20.8 offers the sample download in the empty state', async () => {
    mockApi(() => ({ status: 200, body: [] }))
    renderApp('/app/hs-documents')

    expect(await screen.findByRole('button', { name: 'Download sample document' })).toBeTruthy()
  })

  it('AC-24.4 offers the sample download below the table once documents exist', async () => {
    mockApi(() => ({ status: 200, body: [hsDocumentOf()] }))
    renderApp('/app/hs-documents')

    await screen.findByRole('row', { name: /Fire safety/ })
    expect(screen.getByRole('button', { name: 'Download sample document' })).toBeTruthy()
  })
})
