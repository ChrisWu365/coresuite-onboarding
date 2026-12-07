import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { mockApi, renderApp } from '@/test/render-app'
import type { CandidateStatus } from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const actionNames = () =>
  within(screen.getByRole('region', { name: 'Actions' }))
    .queryAllByRole('button')
    .map((button) => button.textContent)

describe('candidate detail', () => {
  it('shows the summary, the personal fields, the review note and the history oldest first', async () => {
    serveDetail(
      detailOf({
        status: 'ChangesRequested',
        reviewNote: 'Please add your phone number',
        history: [
          { action: 'Created', fromStatus: null, toStatus: 'Draft', reason: null, actor: 'admin', occurredAt: '2026-12-01T00:00:00Z' },
          { action: 'ChangesRequested', fromStatus: 'PendingReview', toStatus: 'ChangesRequested', reason: 'Phone missing', actor: 'admin', occurredAt: '2026-12-02T00:00:00Z' },
          { action: 'DocumentUploaded', fromStatus: null, toStatus: null, reason: 'IdDocs', actor: 'admin', occurredAt: '2026-12-02T01:00:00Z' },
          { action: 'ConvertedToEmployee', fromStatus: null, toStatus: null, reason: 'emp-123', actor: 'admin', occurredAt: '2026-12-03T00:00:00Z' },
          { action: 'StepSaved', fromStatus: null, toStatus: null, reason: 'TaxAndBank', actor: 'candidate', occurredAt: '2026-12-03T01:00:00Z' },
        ],
      }),
    )
    renderApp(`/candidates/${detailId}`)

    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeTruthy()
    // The status badge and the history entry.
    expect(screen.getAllByText('Changes requested')).toHaveLength(2)
    expect(screen.getByText('ada@example.com')).toBeTruthy()
    expect(screen.getByText('Engineer')).toBeTruthy()
    expect(screen.getByText('2 Apr 1990')).toBeTruthy()
    expect(screen.getByText('021 555 0100')).toBeTruthy()
    expect(screen.getByText('1 Queen Street, Auckland')).toBeTruthy()
    expect(screen.getByText('Charles Babbage')).toBeTruthy()
    expect(screen.getByText('021 555 0199')).toBeTruthy()
    expect(screen.getByText('Friend')).toBeTruthy()
    expect(screen.getByRole('note').textContent).toBe('Review note: Please add your phone number')

    const items = within(screen.getByRole('list', { name: 'History' })).getAllByRole('listitem')
    const texts = items.map((item) => item.textContent ?? '')
    expect(texts[0]).toMatch(/^Candidate created1 Dec 2026, 1:00\spm$/)
    expect(texts[1]).toMatch(/^Changes requestedReason: Phone missing2 Dec 2026, 1:00\spm$/)
    expect(texts[2]).toMatch(/^Document uploadedDocument type: ID documents2 Dec 2026, 2:00\spm$/)
    expect(texts[3]).toMatch(/^Converted to employeeEmployee ID: emp-1233 Dec 2026, 1:00\spm$/)
    expect(texts[4]).toMatch(/^Onboarding step saved by the candidateStep: Tax and bank3 Dec 2026, 2:00\spm$/)
  })

  it('marks a missing personal field as not provided and an empty history', async () => {
    serveDetail(detailOf({ status: 'Draft', dateOfBirth: null, phone: null, address: null }))
    renderApp(`/candidates/${detailId}`)

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(screen.getAllByText('Not provided').length).toBeGreaterThanOrEqual(3)
    expect(screen.getByText('No history yet.')).toBeTruthy()
    expect(screen.getByText('No documents uploaded.')).toBeTruthy()
  })

  it('shows the converted state with no action left', async () => {
    serveDetail(detailOf({ status: 'Approved', convertedEmployeeId: 'emp-123' }))
    renderApp(`/candidates/${detailId}`)

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(screen.getByText('Converted to employee')).toBeTruthy()
    expect(screen.getByText(/This candidate is now an employee\./)).toBeTruthy()
    expect(screen.getByRole('link', { name: 'View employee' }).getAttribute('href')).toBe('/employees/emp-123')
    expect(actionNames()).toEqual([])
    expect(screen.queryByRole('button', { name: 'Upload' })).toBeNull()
  })

  it.each<[CandidateStatus, string[]]>([
    ['Draft', ['Regenerate link']],
    ['Submitted', ['Start review', 'Upload']],
    ['PendingReview', ['Approve', 'Request changes', 'Reject', 'Upload']],
    ['ChangesRequested', ['Regenerate link']],
    ['Approved', ['Convert to employee', 'Upload']],
    ['Rejected', ['Upload']],
  ])('offers only the legal actions for %s', async (status, expected) => {
    serveDetail(detailOf({ status }))
    renderApp(`/candidates/${detailId}`)

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(actionNames()).toEqual(expected.filter((name) => name !== 'Upload'))
    expect(!!screen.queryByRole('button', { name: 'Upload' })).toBe(expected.includes('Upload'))
  })

  it('reports a failed load', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Boom' } }))
    renderApp(`/candidates/${detailId}`)

    const alert = await screen.findByRole('alert')
    expect(alert.textContent).toBe('Could not load the candidate. Reload the page to try again.')
    expect(screen.getByRole('button', { name: 'Retry' })).toBeTruthy()
  })

  it('AC-02.39 says "Candidate not found." with a link back and no Retry for an unknown candidate', async () => {
    mockApi(() => ({ status: 404, body: { status: 404, title: 'Not Found' } }))
    renderApp(`/candidates/${detailId}`)

    expect((await screen.findByRole('alert')).textContent).toBe('Candidate not found.')
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
    expect(screen.getByRole('link', { name: 'Back to candidates' }).getAttribute('href')).toBe('/candidates')
  })

  it('retries a failed load and then shows the candidate', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname !== `/api/admin/candidates/${detailId}`) return { status: 200, body: [] }
      return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: detailOf() }
    })
    renderApp(`/candidates/${detailId}`)

    await screen.findByRole('alert', {}, { timeout: 10_000 })
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
  }, 15_000)
})
