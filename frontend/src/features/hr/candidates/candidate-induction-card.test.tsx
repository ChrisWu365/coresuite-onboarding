import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { mockApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue('t')
})

const induction = {
  signedAt: '2026-12-08T01:05:00Z',
  signedAtNz: '8 December 2026 14:05 NZDT',
  ipAddress: '203.0.113.7',
  userAgent: 'TestBrowser/1.0',
  method: 'Typed' as const,
  typedName: 'Augusta Lovelace',
  pdfSha256: 'c'.repeat(64),
  documentId: 'doc-ack-1',
}

const hsDocuments = [
  { hsDocumentId: 'hs-1', title: 'Chiller safety', version: 3, hsDocumentVersionId: 'hv-1', completion: 'QuizPassed' as const, completedAt: '2026-12-08T00:30:00Z', quizAttempts: 2 },
  { hsDocumentId: 'hs-2', title: 'Fire plan', version: 1, hsDocumentVersionId: 'hv-2', completion: 'ReadConfirmed' as const, completedAt: '2026-12-08T00:40:00Z', quizAttempts: 0 },
  { hsDocumentId: 'hs-3', title: 'Allergens', version: 1, hsDocumentVersionId: 'hv-3', completion: null, completedAt: null, quizAttempts: 0 },
]

describe('the induction on the candidate detail', () => {
  it('AC-16.14 shows ReadyForActivation, the outcome of every locked version and the signature evidence', async () => {
    serveDetail(detailOf({ status: 'ReadyForActivation', hsDocuments, induction }))
    renderApp(`/candidates/${detailId}`)

    const agreement = within(await screen.findByRole('region', { name: 'Agreement' }))
    expect(screen.getByText('Ready for activation')).toBeTruthy()
    expect(agreement.getByText(/Quiz passed .*, 2 attempts/)).toBeTruthy()
    expect(agreement.getByText(/Read confirmed /)).toBeTruthy()
    expect(agreement.getByText('Not completed')).toBeTruthy()
    const card = await screen.findByRole('region', { name: 'H&S induction' })
    fireEvent.click(within(card).getByRole('button', { name: 'Show H&S induction details' }))
    for (const text of ['8 December 2026 14:05 NZDT', '203.0.113.7', 'TestBrowser/1.0', 'Typed', 'Augusta Lovelace', 'c'.repeat(64)]) {
      expect(card.textContent).toContain(text)
    }
    expect(card.textContent).toContain('(UTC)')
  })

  it('AC-28.2 AC-28.5 masks the signer IP address and user agent until Show and masks them again on Hide', async () => {
    serveDetail(detailOf({ status: 'ReadyForActivation', induction }))
    renderApp(`/candidates/${detailId}`)

    const card = within(await screen.findByRole('region', { name: 'H&S induction' }))
    expect(card.getByText('203.0.•••.•••')).toBeTruthy()
    expect(card.getByText('TestBrowser/1.0 •••')).toBeTruthy()
    expect(card.queryByText('203.0.113.7')).toBeNull()
    fireEvent.click(card.getByRole('button', { name: 'Show H&S induction details' }))
    expect(card.getByText('203.0.113.7')).toBeTruthy()
    expect(card.getByText('TestBrowser/1.0')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Hide H&S induction details' }))
    expect(card.getByText('203.0.•••.•••')).toBeTruthy()
  })

  it('AC-16.14 words a single attempt in the singular', async () => {
    serveDetail(detailOf({ status: 'ContractSigned', hsDocuments: [{ ...hsDocuments[0]!, quizAttempts: 1 }] }))
    renderApp(`/candidates/${detailId}`)

    expect(await screen.findByText(/Quiz passed .*, 1 attempt$/)).toBeTruthy()
  })

  it('AC-16.14 downloads the acknowledgement through the admin endpoint', async () => {
    const api = serveDetail(detailOf({ status: 'ReadyForActivation', induction }))
    renderApp(`/candidates/${detailId}`)
    Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:pdf'), revokeObjectURL: vi.fn() })
    const saved: string[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })

    fireEvent.click(await screen.findByRole('button', { name: 'Download H&S acknowledgement PDF' }))

    await vi.waitFor(() => expect(saved).toEqual(['H&S acknowledgement (signed).pdf']))
    expect(api.calls.at(-1)!.path).toBe(`/api/admin/candidates/${detailId}/hs-acknowledgement`)
  })

  it('AC-16.14 shows a retryable message when the download fails', async () => {
    mockApi((_method, url) => (url.pathname.endsWith('/hs-acknowledgement') ? { status: 500 } : { status: 200, body: detailOf({ status: 'ReadyForActivation', induction }) }))
    renderApp(`/candidates/${detailId}`)

    fireEvent.click(await screen.findByRole('button', { name: 'Download H&S acknowledgement PDF' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Could not download the H&S acknowledgement. Please try again.')
  })

  it('AC-16.14 shows no induction card before signing', async () => {
    serveDetail(detailOf({ status: 'ContractSigned' }))
    renderApp(`/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    expect(screen.queryByRole('region', { name: 'H&S induction' })).toBeNull()
  })

  it('AC-16.14 labels the induction rows in the history', async () => {
    const entry = (action: string, minute: number) => ({ action, fromStatus: null, toStatus: null, reason: null, actor: 'Ada', occurredAt: `2026-12-08T00:0${minute}:00Z` })
    serveDetail(detailOf({ status: 'ReadyForActivation', history: [entry('HsQuizPassed', 1), entry('HsReadConfirmed', 2), entry('InductionSigned', 3)] }))
    renderApp(`/candidates/${detailId}`)

    expect(await screen.findByText('H&S quiz passed')).toBeTruthy()
    expect(screen.getByText('H&S document read confirmed')).toBeTruthy()
    expect(screen.getByText('H&S induction signed by the candidate')).toBeTruthy()
  })

  it('labels a retried completion email with its job id', async () => {
    const entry = { action: 'EmailRetried', fromStatus: null, toStatus: null, reason: 'job-42', actor: 'Ada', occurredAt: '2026-12-08T00:01:00Z' }
    serveDetail(detailOf({ status: 'ReadyForActivation', history: [entry] }))
    renderApp(`/candidates/${detailId}`)

    expect(await screen.findByText('Completion email retried')).toBeTruthy()
    expect(screen.getByText('Job: job-42')).toBeTruthy()
  })
})
