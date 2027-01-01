import { fireEvent, screen, waitFor, within } from '@testing-library/react'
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
  recipientName: 'Ben Hall',
  status: 'Failed',
  attempts: 5,
  lastError: 'The email service did not answer.',
  sentAt: null,
})

type Reply = { status: number; body?: unknown }

function serve(post: (path: string) => Reply) {
  const calls = { lists: 0, counts: 0, posts: [] as string[] }
  mockApi((method, url) => {
    if (method === 'GET') {
      // The shell's sidebar badges ask for the attention counts on every page.
      if (url.pathname.endsWith('/attention-counts')) {
        calls.counts += 1
        return { status: 200, body: { candidatesNeedingYou: 0, failedEmails: 1 } }
      }
      calls.lists += 1
      return { status: 200, body: outboxPageOf([failed]) }
    }
    calls.posts.push(url.pathname)
    return post(url.pathname)
  })
  return calls
}

const conflict = (message: string): Reply => ({
  status: 409,
  body: { title: 'Conflict', errors: { status: [message] } },
})

describe('AC-05.21 / AC-24.10 retry one failed email', () => {
  it('posts the retry and loads the list again', async () => {
    const calls = serve(() => ({
      status: 200,
      body: { ...failed, status: 'Pending' },
    }))
    renderApp('/app/email-outbox')

    fireEvent.click(within(await screen.findByRole('row', { name: /Ben Hall/ })).getByRole('button', { name: 'Retry email for Ben Hall' }))

    await waitFor(() => expect(calls.lists).toBe(2))
    expect(calls.posts).toEqual(['/api/admin/email-outbox/o-2/retry'])
    // AC-23.10 / AC-24.10: the sidebar's failed-email count (and the alert that reads it) is refreshed too.
    await waitFor(() => expect(calls.counts).toBe(2))
  })

  it('shows the server message of a 409 and refreshes the list', async () => {
    const message = 'An email of this kind is already waiting to be sent to this employee.'
    const calls = serve(() => conflict(message))
    renderApp('/app/email-outbox')

    fireEvent.click(within(await screen.findByRole('row', { name: /Ben Hall/ })).getByRole('button', { name: 'Retry email for Ben Hall' }))

    expect((await screen.findByText(message)).closest('[role="alert"]')).not.toBeNull()
    await waitFor(() => expect(calls.lists).toBe(2))
  })
})

describe('retry error lifetime', () => {
  it('clears the retry error when the filter changes', async () => {
    serve(() => conflict('Not failed.'))
    renderApp('/app/email-outbox')

    fireEvent.click(within(await screen.findByRole('row', { name: /Ben Hall/ })).getByRole('button', { name: 'Retry email for Ben Hall' }))
    expect((await screen.findByText('Not failed.')).closest('[role="alert"]')).not.toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Sent' }))

    await waitFor(() => expect(screen.queryByText('Not failed.')).toBeNull())
  })
})

describe('AC-05.22 retry all failed emails', () => {
  async function openDialog() {
    fireEvent.click(await screen.findByRole('button', { name: 'Retry all failed' }))
    return within(await screen.findByRole('dialog', { name: 'Retry all failed emails' }))
  }

  it('does nothing until confirmed, then shows the result and refreshes the list', async () => {
    const calls = serve(() => ({
      status: 200,
      body: { retriedCount: 3, skippedCount: 2 },
    }))
    renderApp('/app/email-outbox')

    const dialog = await openDialog()
    expect(calls.posts).toEqual([])
    fireEvent.click(dialog.getByRole('button', { name: 'Retry all failed' }))

    expect((await dialog.findByRole('status')).textContent).toBe('Retried 3 · 2 skipped')
    expect(calls.posts).toEqual(['/api/admin/email-outbox/retry-failed'])
    await waitFor(() => expect(calls.lists).toBe(2))
    fireEvent.click(dialog.getByRole('button', { name: 'Close' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  it('cancels without calling the server', async () => {
    const calls = serve(() => ({
      status: 200,
      body: { retriedCount: 0, skippedCount: 0 },
    }))
    renderApp('/app/email-outbox')

    fireEvent.click((await openDialog()).getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(calls.posts).toEqual([])
  })

  it('shows the message of a 409, refreshes the list and lets the admin click again', async () => {
    const message = 'An email of this kind is already waiting to be sent to this employee.'
    let first = true
    const calls = serve(() => {
      const reply: Reply = first ? conflict(message) : { status: 200, body: { retriedCount: 1, skippedCount: 0 } }
      first = false
      return reply
    })
    renderApp('/app/email-outbox')

    const dialog = await openDialog()
    fireEvent.click(dialog.getByRole('button', { name: 'Retry all failed' }))

    expect((await dialog.findByRole('alert')).textContent).toBe(message)
    await waitFor(() => expect(calls.lists).toBe(2))
    fireEvent.click(dialog.getByRole('button', { name: 'Retry all failed' }))
    expect((await dialog.findByRole('status')).textContent).toBe('Retried 1 · 0 skipped')
  })
})
