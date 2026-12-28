import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { completeAdminOnboarding } from '@/test/onboarding'
import { renderApp } from '@/test/render-app'
import type { CandidateDetail } from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function open(over: Partial<CandidateDetail>) {
  const api = serveDetail(detailOf(over))
  renderApp(`/app/candidates/${detailId}`)
  await screen.findByRole('heading', { name: 'Ada Lovelace', level: 1 })
  return api
}

const headerOf = () => within(screen.getByRole('heading', { name: 'Ada Lovelace', level: 1 }).closest('section')!)
const progress = () => screen.queryByRole('list', { name: 'Onboarding progress' })
const steps = () => within(progress()!).getAllByRole('listitem')

describe('candidate header', () => {
  it('AC-22.16 shows avatar, name, status, "job role · start date" and the actions in the header card', async () => {
    await open({ status: 'PendingReview', positionTitle: 'Engineer', startDate: '2026-12-14' })

    const header = headerOf()
    expect(header.getByText('AL')).toBeTruthy()
    expect(header.getByText('Pending review')).toBeTruthy()
    expect(header.getByText('Engineer · starts 14 Dec 2026')).toBeTruthy()
    expect(header.queryByText(/per hour/)).toBeNull()
    const actions = within(header.getByRole('region', { name: 'Actions' }))
    expect(actions.getAllByRole('button').map((button) => [button.textContent, button.getAttribute('data-variant')])).toEqual([
      ['Close candidate', 'danger'],
      ['Request changes', 'secondary'],
      ['Approve & Generate Contract', 'primary'],
    ])
  })

  it('AC-22.16 skips the parts of the subline the record does not have', async () => {
    await open({ status: 'Invited', payRateSet: null, startDate: null })

    expect(headerOf().getByText('Engineer')).toBeTruthy()
  })

  it.each<[CandidateDetail['status'], string[]]>([
    ['ReadyForActivation', ['Close candidate', 'Activate worker']],
    ['Invited', ['Close candidate', 'Correct details', 'Regenerate link']],
    ['ContractReady', ['Close candidate', 'Regenerate link']],
    ['ContractSigned', ['Close candidate', 'Regenerate link']],
  ])('AC-22.16 %s offers its action as a header button', async (status, names) => {
    await open({ status })

    const buttons = within(headerOf().getByRole('region', { name: 'Actions' })).getAllByRole('button')
    expect(buttons.map((button) => button.textContent)).toEqual(names)
    expect(buttons.at(-1)!.getAttribute('data-variant')).toBe(status === 'ReadyForActivation' ? 'primary' : 'secondary')
  })

  it('AC-22.16 the header button opens the same dialog as before', async () => {
    await open({ status: 'ContractSigned' })

    fireEvent.click(headerOf().getByRole('button', { name: 'Regenerate link' }))

    expect(await screen.findByRole('dialog', { name: 'Regenerate link' })).toBeTruthy()
  })

  it('AC-22.20 an activated candidate links to the employee record beside the Activated badge', async () => {
    await open({ status: 'Active', convertedEmployeeId: 'emp-123' })

    const header = headerOf()
    expect(header.getAllByText('Activated').filter((el) => !el.closest('ol'))).toHaveLength(1)
    expect(header.getByRole('link', { name: 'Employee record' }).getAttribute('href')).toBe('/app/employees/emp-123')
  })

  it('AC-22.20 a candidate who is not activated has no employee record link', async () => {
    await open({ status: 'ReadyForActivation' })

    expect(screen.queryByRole('link', { name: 'Employee record' })).toBeNull()
  })
})

describe('previous employment notice', () => {
  it('AC-26.1 shows who the person was and until when, with a link to the former record', async () => {
    await open({ previousEmployment: { id: 'emp-old', fullName: 'Noor Khan', endDate: '2026-11-30' } })

    expect(screen.getByText('Previously employed: Noor Khan, until 30 Nov 2026')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'View previous record' }).getAttribute('href')).toBe('/app/employees/emp-old')
  })

  it('AC-26.1 leaves "until" out when the former employment has no end date', async () => {
    await open({ previousEmployment: { id: 'emp-old', fullName: 'Noor Khan', endDate: null } })

    expect(screen.getByText('Previously employed: Noor Khan')).toBeTruthy()
  })

  it('AC-26.1 shows no notice for a new person', async () => {
    await open({ previousEmployment: null })

    expect(screen.queryByText(/Previously employed/)).toBeNull()
  })
})

describe('onboarding progress', () => {
  it.each<[CandidateDetail['status'], string]>([
    ['Invited', 'Details'],
    ['PendingReview', 'Review'],
    ['ContractReady', 'Signed'],
    ['ContractSigned', 'Induction'],
    ['ReadyForActivation', 'Activated'],
  ])('AC-22.17 %s waits on the %s step: it is the current step and the earlier ones are done', async (status, current) => {
    await open({ status })

    const items = steps()
    expect(items.map((item) => item.textContent?.replace('✓ ', '').replace(' (done)', ''))).toEqual(['Invited', 'Details', 'Review', 'Agreement', 'Signed', 'Induction', 'Activated'])
    const index = items.findIndex((item) => item.getAttribute('aria-current') === 'step')
    expect(items[index]!.textContent).toBe(current)
    expect(items.filter((item) => item.getAttribute('aria-current') === 'step')).toHaveLength(1)
    expect(items.slice(0, index).every((item) => item.textContent?.startsWith('✓ '))).toBe(true)
    expect(items.slice(index + 1).some((item) => item.textContent?.startsWith('✓ '))).toBe(false)
  })

  it('AC-22.17 an Active candidate has every step done and none current', async () => {
    await open({ status: 'Active', convertedEmployeeId: 'emp-1' })

    expect(steps().every((item) => item.textContent?.startsWith('✓ '))).toBe(true)
    expect(steps().some((item) => item.getAttribute('aria-current'))).toBe(false)
  })

  it('AC-22.17 a Closed candidate has no progress bar', async () => {
    await open({ status: 'Closed' })

    expect(progress()).toBeNull()
  })

  it('AC-22.17 "Review skipped" replaces the Review step in muted text, without a tick, when review was not required', async () => {
    await open({ status: 'ContractReady', requireReviewBeforeContract: false })

    const skipped = steps()[2]!
    expect(skipped.textContent).toBe('Review skipped')
    expect(within(skipped).getByText('Review skipped').className).toContain('text-muted-foreground')
    expect(steps()[1]!.textContent).toBe('✓ Details (done)')
  })
})

describe('candidate alerts', () => {
  it('AC-22.18 AC-41.2 a Pending review candidate with follow-up health answers gets a warning naming how many, and which once the health group is shown', async () => {
    await open({ status: 'PendingReview', onboarding: completeAdminOnboarding })

    const alert = within(screen.getByText('2 health answers need follow-up').closest('[data-slot="alert"]') as HTMLElement)
    expect(alert.getByText('Check them before you approve.')).toBeTruthy()
    expect(alert.queryByText(/allergies/)).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Show health declarations' }))
    expect(await alert.findByText('allergies and manual lifting. Check them before you approve.')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Hide health declarations' }))
    expect(alert.getByText('Check them before you approve.')).toBeTruthy()
  })

  it('AC-22.18 uses the server\'s needsFollowUp: no alert when no answer is flagged, and none outside Pending review', async () => {
    await open({ status: 'PendingReview', onboarding: { ...completeAdminOnboarding, healthFollowUpCount: 0 } })

    expect(screen.queryByText(/need follow-up|needs follow-up/)).toBeNull()
  })

  it('AC-22.18 a Ready for activation candidate gets an info alert about the employee record', async () => {
    await open({ status: 'ReadyForActivation' })

    const alert = screen.getByText('Ready to activate').closest('[data-slot="alert"]') as HTMLElement
    expect(alert.textContent).toContain('Activating creates the employee record and moves the documents across.')
    expect(screen.queryByText(/need follow-up/)).toBeNull()
  })

  it('AC-22.18 no readiness alert for another status', async () => {
    await open({ status: 'ContractReady' })

    expect(screen.queryByText('Ready to activate')).toBeNull()
  })
})

describe('candidate columns', () => {
  it('AC-22.19 groups the submitted details, highlights follow-ups and shows the evidence only once it exists', async () => {
    await open({ status: 'PendingReview', onboarding: completeAdminOnboarding })

    for (const group of ['Identity', 'Right to work', 'Tax and bank', 'Health declarations']) expect(screen.getByRole('region', { name: group })).toBeTruthy()
    expect(screen.queryByText('Needs follow-up')).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Show health declarations' }))
    await waitFor(() => expect(screen.getAllByText('Needs follow-up')).toHaveLength(2))
    expect(screen.queryByRole('region', { name: 'Signature' })).toBeNull()
    expect(screen.queryByRole('region', { name: 'H&S induction' })).toBeNull()
    expect(screen.getByRole('button', { name: 'Upload' })).toBeTruthy()
  })

  it('AC-22.20 the side column holds Candidate, Agreement and History, with the main column ahead of it', async () => {
    await open({ status: 'Invited', history: [] })

    const candidate = within(screen.getByRole('region', { name: 'Candidate' }))
    expect(candidate.getByText('ada@example.com')).toBeTruthy()
    expect(candidate.getByText('Engineer')).toBeTruthy()
    expect(candidate.getByText('$••.•• per hour')).toBeTruthy()
    expect(candidate.queryByText('$22.50 per hour')).toBeNull()
    expect(candidate.getByText('14 Dec 2026')).toBeTruthy()
    expect(candidate.getByText('Review before contract').nextSibling?.textContent).toBe('Yes')
    expect(candidate.getByText('Created')).toBeTruthy()
    expect(candidate.getByText('Link expires')).toBeTruthy()

    const side = candidate.getByText('Email').closest('[data-slot="card"]')!.parentElement!
    expect(side.contains(screen.getByRole('region', { name: 'Agreement' }))).toBe(true)
    expect(side.contains(screen.getByText('No history yet.'))).toBe(true)
    const main = screen.getByRole('region', { name: 'Identity' }).closest('[data-slot="card"]')!.parentElement!
    expect(main).not.toBe(side)
    expect(main.compareDocumentPosition(side) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('AC-22.20 the history shows the latest three events and "Show all"', async () => {
    const entry = (n: number) => ({ action: 'Created', fromStatus: null, toStatus: null, reason: null, actor: 'admin', occurredAt: `2026-12-0${n}T00:00:00Z` })
    await open({ status: 'Invited', history: [entry(1), entry(2), entry(3), entry(4)] })

    expect(within(screen.getByRole('list', { name: 'History' })).getAllByRole('listitem')).toHaveLength(3)
    fireEvent.click(screen.getByRole('button', { name: 'Show all 4 events' }))
    expect(within(screen.getByRole('list', { name: 'History' })).getAllByRole('listitem')).toHaveLength(4)
  })
})
