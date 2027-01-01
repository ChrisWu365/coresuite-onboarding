import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import { outboxItemOf, outboxPageOf } from './email-outbox-fixtures'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('AC-16.12 candidate emails in the outbox', () => {
  const completion = outboxItemOf({
    id: 'o-9',
    kind: 'OnboardingComplete',
    employeeId: null,
    candidateId: 'c-1',
    recipientName: 'Ada Lovelace',
    status: 'Failed',
    attempts: 5,
    lastError: 'The email service did not answer.',
    sentAt: null,
  })

  it('AC-24.9 shows the readable kind, the recipient name linked to the candidate, and that it is a candidate', async () => {
    mockApi(() => ({ status: 200, body: outboxPageOf([completion, outboxItemOf()]) }))
    renderApp('/app/email-outbox')

    const row = within(await screen.findByRole('row', { name: /Ada Lovelace/ }))
    expect(row.getByText('Onboarding complete')).toBeTruthy()
    expect(row.getByRole('link', { name: 'Ada Lovelace' }).getAttribute('href')).toBe('/app/candidates/c-1')
    expect(row.getByText('Candidate')).toBeTruthy()
    const employee = within(screen.getByRole('row', { name: /Aroha Ngata/ }))
    expect(employee.getByText('Employee')).toBeTruthy()
    expect(employee.getByRole('link', { name: 'Aroha Ngata' }).getAttribute('href')).toBe('/app/employees/e-1')
  })

  it('retries a failed candidate email by recipient name', async () => {
    mockApi(() => ({ status: 200, body: outboxPageOf([completion]) }))
    renderApp('/app/email-outbox')

    expect(await screen.findByRole('button', { name: 'Retry email for Ada Lovelace' })).toBeTruthy()
  })
})
