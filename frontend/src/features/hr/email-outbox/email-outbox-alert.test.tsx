import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import { outboxItemOf, outboxPageOf } from './email-outbox-fixtures'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const failed = outboxItemOf({
  id: 'o-2',
  employeeId: 'e-2',
  recipientName: 'Ben Hall',
  status: 'Failed',
  attempts: 5,
  lastError: 'The email service did not answer.',
  sentAt: null,
})

describe('AC-24.8 failed emails alert', () => {
  function serveWithCounts(failedEmails: number) {
    mockApi((_m, url) =>
      url.pathname.endsWith('/attention-counts')
        ? { status: 200, body: { candidatesNeedingYou: 0, failedEmails } }
        : { status: 200, body: outboxPageOf([outboxItemOf(), failed]) },
    )
  }

  it('AC-24.8 shows a danger alert with the count on any tab and the count on the Failed tab', async () => {
    serveWithCounts(2)
    renderApp('/app/email-outbox?status=Sent')

    const alert = await screen.findByRole('alert')
    expect(alert.textContent).toContain('2 emails failed to send')
    expect(alert.textContent).toContain('Retry them one by one, or all at once from the header.')
    expect(alert.className).toContain('bg-danger-soft')
    const tab = screen.getByRole('button', { name: 'Failed 2' })
    expect(within(tab).getByText('2').className).toContain('text-danger')
  })

  it('AC-24.8 reads "1 email failed to send" for one', async () => {
    serveWithCounts(1)
    renderApp('/app/email-outbox')

    expect((await screen.findByRole('alert')).textContent).toContain('1 email failed to send')
  })

  it('AC-24.8 shows no alert and no tab count when nothing failed', async () => {
    serveWithCounts(0)
    renderApp('/app/email-outbox')

    await screen.findByText('Ben Hall')
    expect(screen.queryByRole('alert')).toBeNull()
    expect(screen.getByRole('button', { name: 'Failed' })).toBeTruthy()
  })

  it('AC-24.9 keeps Retry all failed in the page header', async () => {
    serveWithCounts(2)
    renderApp('/app/email-outbox')

    expect(await screen.findByRole('button', { name: 'Retry all failed' })).toBeTruthy()
  })
})
