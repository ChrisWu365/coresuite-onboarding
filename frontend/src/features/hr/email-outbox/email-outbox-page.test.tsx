import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, mockUnansweredApi, renderApp } from '@/test/render-app'
import { outboxItemOf, outboxPageOf } from './email-outbox-fixtures'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

afterEach(() => {
  vi.useRealTimers()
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
const pending = outboxItemOf({
  id: 'o-3',
  recipientName: 'Cara Lee',
  status: 'Pending',
  attempts: 1,
  sentAt: null,
  nextAttemptAt: '2026-12-06T01:00:00Z',
})

describe('AC-05.21 email outbox list', () => {
  it('AC-24.9 lists kind, employee link, status with its last error under it, attempts and Auckland dates', async () => {
    mockApi(() => ({
      status: 200,
      body: outboxPageOf([outboxItemOf(), failed, pending]),
    }))
    // Before the pending job's next attempt: a time still to come is shown as it is.
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-12-06T00:00:00Z') })
    renderApp('/app/email-outbox')

    const sent = within(await screen.findByRole('row', { name: /Aroha Ngata/ }))
    expect(sent.getByText('H&S link')).toBeTruthy()
    expect(sent.getByRole('link', { name: 'Aroha Ngata' }).getAttribute('href')).toBe('/app/employees/e-1')
    expect(sent.getByText('Sent').className).toContain('bg-success-soft')
    expect(sent.getByText(/6 Dec 2026, 12:30/)).toBeTruthy()
    expect(sent.getByText(/6 Dec 2026, 12:31/)).toBeTruthy()
    expect(sent.queryByRole('button', { name: /Retry/ })).toBeNull()

    const fail = within(screen.getByRole('row', { name: /Ben Hall/ }))
    expect(fail.getByText('Failed').className).toContain('bg-danger-soft')
    // The last error sits under the badge in the danger colour; there is no separate column.
    expect(fail.getByText('The email service did not answer.').className).toContain('text-danger')
    expect(fail.getByText('The email service did not answer.').previousElementSibling?.textContent).toBe('Failed')
    expect(screen.queryByRole('columnheader', { name: 'Last error' })).toBeNull()
    expect(fail.getByText('5')).toBeTruthy()
    expect(fail.getByRole('button', { name: 'Retry email for Ben Hall' })).toBeTruthy()

    const wait = within(screen.getByRole('row', { name: /Cara Lee/ }))
    expect(wait.getByText('Pending').className).toContain('bg-warning-soft')
    expect(wait.getByText(/6 Dec 2026, 2:00/)).toBeTruthy()
  })

  it('AC-53.20 says "Waiting to be sent" for a waiting job whose time has come', async () => {
    mockApi(() => ({ status: 200, body: outboxPageOf([{ ...pending, nextAttemptAt: '2026-01-01T00:00:00Z' }]) }))
    renderApp('/app/email-outbox')

    const row = within(await screen.findByRole('row', { name: /Cara Lee/ }))
    expect(row.getByText('Waiting to be sent')).toBeTruthy()
    expect(row.queryByText(/1 Jan 2026/)).toBeNull()
  })

  it('AC-24.10 asks for the filtered status and page from the URL and switches filter with the filter buttons', async () => {
    const urls: string[] = []
    mockApi((_m, url) => {
      // The sidebar badge request shares the page: count the outbox requests only.
      if (url.pathname.endsWith('/email-outbox')) urls.push(url.search)
      return { status: 200, body: outboxPageOf([failed], { totalCount: 1 }) }
    })
    const router = renderApp('/app/email-outbox?status=Failed')

    await screen.findByText('Ben Hall')
    expect(urls[0]).toContain('status=Failed')
    expect(screen.getByRole('button', { name: 'Failed' }).getAttribute('aria-pressed')).toBe('true')

    fireEvent.click(screen.getByRole('button', { name: 'Pending' }))

    await waitFor(() => expect(urls.at(-1)).toContain('status=Pending'))
    expect(router.state.location.search).toEqual({ status: 'Pending' })
    fireEvent.click(screen.getByRole('button', { name: 'All' }))
    await waitFor(() => expect(urls.at(-1)).not.toContain('status='))
  })

  it('AC-24.10 shows the range and pages with Previous and Next', async () => {
    const pages: string[] = []
    mockApi((_m, url) => {
      const page = url.searchParams.get('page') ?? '1'
      pages.push(page)
      return {
        status: 200,
        body: outboxPageOf([outboxItemOf({ id: `o-p${page}` })], {
          totalCount: 120,
          page: Number(page),
        }),
      }
    })
    const router = renderApp('/app/email-outbox')

    expect(await screen.findByText('Showing 1–50 of 120')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Previous' }).getAttribute('aria-disabled')).toBe('true')
    fireEvent.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('Showing 51–100 of 120')).toBeTruthy()
    expect(router.state.location.search).toEqual({ page: 2 })
    fireEvent.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('Showing 101–120 of 120')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Next' }).getAttribute('aria-disabled')).toBe('true')
    fireEvent.click(screen.getByRole('button', { name: 'Previous' }))
    expect(await screen.findByText('Showing 51–100 of 120')).toBeTruthy()
    expect(pages).toContain('3')
  })

  it('AC-24.10 falls back to page 1 for an out-of-range page in the URL', async () => {
    const urls: string[] = []
    mockApi((_m, url) => {
      // The sidebar badge request shares the page: count the outbox requests only.
      if (url.pathname.endsWith('/email-outbox')) urls.push(url.search)
      return { status: 200, body: outboxPageOf([failed]) }
    })
    renderApp('/app/email-outbox?page=1e21')

    await screen.findByText('Ben Hall')
    expect(urls[0]).toContain('page=1')
    expect(urls[0]).not.toContain('e21')
  })

  it('shows the empty state', async () => {
    mockApi(() => ({ status: 200, body: outboxPageOf([]) }))
    renderApp('/app/email-outbox')

    expect(await screen.findByText('No emails in the log.')).toBeTruthy()
  })

  it('offers a way back from a page past the end', async () => {
    mockApi(() => ({
      status: 200,
      body: outboxPageOf([], { totalCount: 3, page: 4 }),
    }))
    const router = renderApp('/app/email-outbox?page=4')

    fireEvent.click(await screen.findByRole('button', { name: 'Back to the first page' }))

    await waitFor(() => expect(router.state.location.search).toEqual({}))
  })

  it('shows a loading state while the list loads', async () => {
    mockUnansweredApi()
    renderApp('/app/email-outbox')
    expect(await screen.findByText('Loading the email log…')).toBeTruthy()
  })

  it('shows an error with Retry that loads the list again', async () => {
    let fail = true
    mockApi(() => (fail ? { status: 500, body: { title: 'x' } } : { status: 200, body: outboxPageOf([failed]) }))
    renderApp('/app/email-outbox')

    expect((await screen.findByRole('alert')).textContent).toBe('Could not load the email log.')
    fail = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText('Ben Hall')).toBeTruthy()
  })
})

describe('AC-05.21 / AC-05.23 cancelled emails', () => {
  const cancelled = outboxItemOf({
    id: 'o-4',
    employeeId: 'e-4',
    recipientName: 'Dan Wu',
    status: 'Cancelled',
    attempts: 2,
    sentAt: null,
  })

  it('filters by Cancelled and sends status=Cancelled', async () => {
    const urls: string[] = []
    mockApi((_m, url) => {
      // The sidebar badge request shares the page: count the outbox requests only.
      if (url.pathname.endsWith('/email-outbox')) urls.push(url.search)
      return { status: 200, body: outboxPageOf([pending]) }
    })
    const router = renderApp('/app/email-outbox')

    await screen.findByText('Cara Lee')
    fireEvent.click(screen.getByRole('button', { name: 'Cancelled' }))

    await waitFor(() => expect(urls.at(-1)).toContain('status=Cancelled'))
    expect(router.state.location.search).toEqual({ status: 'Cancelled' })
    expect(screen.getByRole('button', { name: 'Cancelled' }).getAttribute('aria-pressed')).toBe('true')
  })

  it('accepts status=Cancelled from the URL', async () => {
    const urls: string[] = []
    mockApi((_m, url) => {
      // The sidebar badge request shares the page: count the outbox requests only.
      if (url.pathname.endsWith('/email-outbox')) urls.push(url.search)
      return { status: 200, body: outboxPageOf([cancelled]) }
    })
    renderApp('/app/email-outbox?status=Cancelled')

    await screen.findByText('Dan Wu')
    expect(urls[0]).toContain('status=Cancelled')
    expect(screen.getByRole('button', { name: 'Cancelled' }).getAttribute('aria-pressed')).toBe('true')
  })

  it('shows a grey badge, no next attempt and no retry button for a cancelled row', async () => {
    mockApi(() => ({ status: 200, body: outboxPageOf([cancelled]) }))
    renderApp('/app/email-outbox')

    const row = within(await screen.findByRole('row', { name: /Dan Wu/ }))
    expect(row.getByText('Cancelled').className).toContain('bg-neutral-soft')
    expect(row.queryByRole('button', { name: /Retry/ })).toBeNull()
    expect(row.queryByText(/6 Dec 2026, 12:30 pm/)).toBeTruthy() // created only
    expect(row.getAllByText(/6 Dec 2026/)).toHaveLength(1)
  })
})
