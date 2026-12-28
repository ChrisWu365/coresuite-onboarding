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
  it('AC-13.19 shows the summary, the personal fields, the review note and the history oldest first', async () => {
    serveDetail(
      detailOf({
        status: 'Invited',
        reviewNote: 'Please add your phone number',
        history: [
          { action: 'Created', fromStatus: null, toStatus: 'Draft', reason: null, actor: 'admin', occurredAt: '2026-12-01T00:00:00Z' },
          { action: 'ChangesRequested', fromStatus: 'PendingReview', toStatus: 'Invited', reason: 'Phone missing', actor: 'admin', occurredAt: '2026-12-02T00:00:00Z' },
          { action: 'DocumentUploaded', fromStatus: null, toStatus: null, reason: 'IdDocs', actor: 'admin', occurredAt: '2026-12-02T01:00:00Z' },
          { action: 'ConvertedToEmployee', fromStatus: null, toStatus: null, reason: 'emp-123', actor: 'admin', occurredAt: '2026-12-03T00:00:00Z' },
          // Rows from before the state machine keep their old action names.
          { action: 'ReviewStarted', fromStatus: 'Submitted', toStatus: 'PendingReview', reason: null, actor: 'admin', occurredAt: '2026-12-03T02:00:00Z' },
          { action: 'StepSaved', fromStatus: null, toStatus: null, reason: 'TaxAndBank', actor: 'candidate', occurredAt: '2026-12-03T01:00:00Z' },
        ],
      }),
    )
    renderApp(`/app/candidates/${detailId}`)

    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeTruthy()
    // AC-22.9: the panel shows the latest three events until "Show all".
    fireEvent.click(screen.getByRole('button', { name: 'Show all 6 events' }))
    // The progress bar also names its "Invited" step, so look outside it.
    expect(screen.getAllByText('Invited').filter((el) => !el.closest('[aria-label="Onboarding progress"]'))).toHaveLength(1)
    expect(screen.getAllByText('Changes requested')).toHaveLength(2) // the history row and the alert (AC-46.22)
    expect(screen.getByText('ada@example.com')).toBeTruthy()
    expect(screen.getByText('Engineer')).toBeTruthy()
    expect(screen.getByText('•• ••• 1990')).toBeTruthy() // AC-28.2
    expect(screen.getByText('021 555 0100')).toBeTruthy()
    expect(screen.getByText('•••, Auckland')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Show identity details' }))
    expect(await screen.findByText('2 Apr 1990')).toBeTruthy()
    expect(screen.getByText('1 Queen Street, Auckland')).toBeTruthy()
    expect(screen.getByText('Charles Babbage')).toBeTruthy()
    expect(screen.getByText('021 555 0199')).toBeTruthy()
    expect(screen.getByText('Friend')).toBeTruthy()
    expect(screen.getByText('Reason: Please add your phone number')).toBeTruthy()

    const items = within(screen.getByRole('list', { name: 'History' })).getAllByRole('listitem')
    const texts = items.map((item) => item.textContent ?? '')
    expect(texts[0]).toMatch(/^Candidate created1 Dec 2026, 1:00\spm$/)
    expect(texts[1]).toMatch(/^Changes requestedReason: Phone missing2 Dec 2026, 1:00\spm$/)
    expect(texts[2]).toMatch(/^Document uploadedDocument type: ID documents2 Dec 2026, 2:00\spm$/)
    expect(texts[3]).toMatch(/^Converted to employeeEmployee ID: emp-1233 Dec 2026, 1:00\spm$/)
    expect(texts[4]).toMatch(/^Review started3 Dec 2026, 3:00\spm$/)
    expect(texts[5]).toMatch(/^Onboarding step saved by the candidateStep: Tax and bank3 Dec 2026, 2:00\spm$/)
  })

  it('AC-46.1 AC-46.20 words the history of closing and correcting, and keeps the old rejections', async () => {
    const row = (action: string, reason: string, day: number) => ({ action, fromStatus: null, toStatus: null, reason, actor: 'admin', occurredAt: `2026-12-0${day}T00:00:00Z` })
    serveDetail(
      detailOf({
        status: 'Closed',
        history: [row('Rejected', 'Old reason', 1), row('InvitationCorrected', 'email, positionTitle', 2), row('Closed', 'Took another job.', 3)],
      }),
    )
    renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    const texts = within(screen.getByRole('list', { name: 'History' })).getAllByRole('listitem').map((item) => item.textContent ?? '')
    expect(texts[0]).toContain('RejectedReason: Old reason')
    expect(texts[1]).toContain('Details correctedChanged: email, job role')
    expect(texts[2]).toContain('Candidate closedReason: Took another job.')
  })

  it('AC-17.6 labels the Activated history row and names the employee', async () => {
    serveDetail(
      detailOf({
        status: 'Active',
        convertedEmployeeId: 'emp-123',
        history: [{ action: 'Activated', fromStatus: 'ReadyForActivation', toStatus: 'Active', reason: 'emp-123', actor: 'admin', occurredAt: '2026-12-03T00:00:00Z' }],
      }),
    )
    renderApp(`/app/candidates/${detailId}`)

    expect(await screen.findByText('Worker activated')).toBeTruthy()
    expect(screen.getByText('Employee ID: emp-123')).toBeTruthy()
  })

  it('marks a missing personal field as not provided and an empty history', async () => {
    serveDetail(detailOf({ status: 'Invited', dateOfBirthMasked: null, phone: null, addressMasked: null }))
    renderApp(`/app/candidates/${detailId}`)

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(screen.getAllByText('Not provided').length).toBeGreaterThanOrEqual(3)
    expect(screen.getByText('No history yet.')).toBeTruthy()
    expect(screen.getByText('No documents uploaded.')).toBeTruthy()
  })

  it('AC-17.15 shows the activated state with a link to the employee and no action left', async () => {
    serveDetail(detailOf({ status: 'Active', convertedEmployeeId: 'emp-123' }))
    renderApp(`/app/candidates/${detailId}`)

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(screen.getAllByText('Activated').filter((el) => !el.closest('[aria-label="Onboarding progress"]'))).toHaveLength(1)
    expect(screen.getByText(/This worker was activated and is now an employee\./)).toBeTruthy()
    expect(screen.getByRole('link', { name: 'View employee' }).getAttribute('href')).toBe('/app/employees/emp-123')
    expect(actionNames()).toEqual([])
    expect(screen.queryByRole('button', { name: 'Upload' })).toBeNull()
  })

  it.each<[CandidateStatus, string[]]>([
    ['Invited', ['Close candidate', 'Correct details', 'Regenerate link']],
    ['DetailsSubmitted', ['Upload']],
    ['PendingReview', ['Close candidate', 'Request changes', 'Approve & Generate Contract', 'Upload']],
    ['ContractReady', ['Close candidate', 'Regenerate link', 'Upload']],
    // AC-22.16: a signed candidate who lost the link can still reach the H&S induction.
    ['ContractSigned', ['Close candidate', 'Regenerate link']],
    ['ReadyForActivation', ['Close candidate', 'Activate worker', 'Upload']],
    ['Closed', ['Upload']],
  ])('AC-13.5 AC-17.2 AC-22.16 offers only the legal actions for %s', async (status, expected) => {
    serveDetail(detailOf({ status }))
    renderApp(`/app/candidates/${detailId}`)

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    expect(actionNames()).toEqual(expected.filter((name) => name !== 'Upload'))
    expect(!!screen.queryByRole('button', { name: 'Upload' })).toBe(expected.includes('Upload'))
  })

  it('AC-13.19 shows the start date, the review setting, the locked versions and the agreement with an admin download', async () => {
    serveDetail(
      detailOf({
        status: 'ContractReady',
        requireReviewBeforeContract: false,
        hsDocuments: [{ hsDocumentId: 'hs-1', title: 'Chiller safety', version: 3, hsDocumentVersionId: 'hv-1', completion: null, completedAt: null, quizAttempts: 0 }],
        agreement: {
          contractId: 'c-1',
          title: 'Standard agreement',
          status: 'Sent',
          generatedAt: '2026-12-03T01:00:00Z',
          document: { id: 'doc-agreement', documentTypeId: 6, documentTypeCode: 'EmploymentContracts', originalFileName: 'agreement.pdf', sizeBytes: 100, createdAt: '2026-12-03T01:00:00Z', updatedAt: '2026-12-03T01:00:00Z' },
        },
      }),
    )
    renderApp(`/app/candidates/${detailId}`)

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    const agreement = within(screen.getByRole('region', { name: 'Agreement' }))
    expect(screen.getByText('14 Dec 2026')).toBeTruthy()
    expect(screen.getByText('Review before contract').nextSibling?.textContent).toBe('No')
    expect(agreement.getByText('Standard agreement, version 2')).toBeTruthy()
    expect(agreement.getByText('Chiller safety, version 3')).toBeTruthy()
    expect(agreement.getByText(/Standard agreement, Sent, generated/)).toBeTruthy()
    expect(agreement.getByRole('button', { name: 'Download agreement PDF' })).toBeTruthy()
  })

  it('AC-13.19 says no agreement is generated yet and offers no download', async () => {
    serveDetail(detailOf({ status: 'PendingReview' }))
    renderApp(`/app/candidates/${detailId}`)

    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    const agreement = within(screen.getByRole('region', { name: 'Agreement' }))
    expect(agreement.getByText('Not generated yet')).toBeTruthy()
    expect(agreement.queryByRole('button')).toBeNull()
    expect(agreement.getByText('None locked')).toBeTruthy()
  })

  it('reports a failed load', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Boom' } }))
    renderApp(`/app/candidates/${detailId}`)

    const alert = await screen.findByRole('alert')
    expect(alert.textContent).toBe('Could not load the candidate. Reload the page to try again.')
    expect(screen.getByRole('button', { name: 'Retry' })).toBeTruthy()
  })

  it('AC-02.39 says "Candidate not found." with a link back and no Retry for an unknown candidate', async () => {
    mockApi(() => ({ status: 404, body: { status: 404, title: 'Not Found' } }))
    renderApp(`/app/candidates/${detailId}`)

    expect((await screen.findByRole('alert')).textContent).toBe('Candidate not found.')
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
    expect(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Candidates' }).getAttribute('href')).toBe('/app/candidates')
  })

  it('retries a failed load and then shows the candidate', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname !== `/api/admin/candidates/${detailId}`) return { status: 200, body: [] }
      return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: detailOf() }
    })
    renderApp(`/app/candidates/${detailId}`)

    await screen.findByRole('alert', {}, { timeout: 10_000 })
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
  }, 15_000)
})
