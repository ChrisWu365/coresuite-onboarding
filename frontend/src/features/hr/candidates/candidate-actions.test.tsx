import { QueryClient } from '@tanstack/react-query'
import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'
import type { CandidateStatus } from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function open(status: CandidateStatus, write?: Parameters<typeof serveDetail>[1], convertedEmployeeId: string | null = null) {
  const api = serveDetail(detailOf({ status, convertedEmployeeId }), write)
  renderApp(`/candidates/${detailId}`)
  await screen.findByRole('heading', { name: 'Ada Lovelace' })
  return api
}

const click = (name: string) => fireEvent.click(screen.getByRole('button', { name }))

describe('start review and approve', () => {
  it('starts the review and shows the new state', async () => {
    const api = await open('Submitted', () => {
      api.set(detailOf({ status: 'PendingReview' }))
      return { status: 200 }
    })

    click('Start review')

    expect(await screen.findByRole('button', { name: 'Approve' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Start review' })).toBeNull()
    expect(api.writes().map((w) => w.path)).toEqual([`/api/admin/candidates/${detailId}/start-review`])
  })

  it('approves from PendingReview', async () => {
    const api = await open('PendingReview', () => {
      api.set(detailOf({ status: 'Approved' }))
      return { status: 200 }
    })

    click('Approve')

    expect(await screen.findByRole('button', { name: 'Convert to employee' })).toBeTruthy()
    expect(api.writes().map((w) => w.path)).toEqual([`/api/admin/candidates/${detailId}/approve`])
  })

  it('disables the actions while the request runs', async () => {
    let release: () => void = () => {}
    const api = await open('Submitted', () => ({ status: 200 }))
    const gate = new Promise<void>((resolve) => (release = resolve))
    const fetchMock = vi.mocked(fetch)
    const original = fetchMock.getMockImplementation()!
    fetchMock.mockImplementation(async (input, init) => {
      if ((input as Request).method === 'POST') await gate
      return original(input, init)
    })

    click('Start review')

    expect((await screen.findByRole('status')).textContent).toBe('Working…')
    expect((screen.getByRole('button', { name: 'Start review' }) as HTMLButtonElement).disabled).toBe(true)
    release()
    await waitFor(() => expect(screen.queryByRole('status')).toBeNull())
    expect(api.writes()).toHaveLength(1)
  })

  it('shows the 409 message and refetches the candidate', async () => {
    const api = await open('Submitted', () => {
      api.set(detailOf({ status: 'PendingReview' }))
      return { status: 409, body: { title: 'Conflict', errors: { status: ['The candidate is not waiting for review.'] } } }
    })

    click('Start review')

    expect((await screen.findByRole('alert')).textContent).toBe('The candidate is not waiting for review.')
    // The refetch brings in what the server really has.
    expect(await screen.findByRole('button', { name: 'Approve' })).toBeTruthy()
  })

  it('falls back to a generic message for an unexpected failure', async () => {
    await open('Submitted', () => ({ status: 500, body: { title: 'Server error' } }))

    click('Start review')

    expect((await screen.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
  })
})

describe('reason dialog', () => {
  it.each([
    ['Request changes', 'Request changes', 'request-changes'],
    ['Reject', 'Reject candidate', 'reject'],
  ])('%s needs a reason and sends it', async (name, title, route) => {
    const api = await open('PendingReview', () => {
      api.set(detailOf({ status: 'ChangesRequested' }))
      return { status: 200 }
    })

    click(name)
    const dialog = within(await screen.findByRole('dialog', { name: title }))
    fireEvent.click(dialog.getByRole('button', { name }))
    expect((await dialog.findByRole('alert')).textContent).toBe('Reason is required.')
    expect(api.writes()).toHaveLength(0)

    fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: '   ' } })
    fireEvent.click(dialog.getByRole('button', { name }))
    expect((await dialog.findByRole('alert')).textContent).toBe('Reason is required.')

    fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: ' Phone is missing ' } })
    fireEvent.click(dialog.getByRole('button', { name }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()).toHaveLength(1)
    expect(api.writes()[0]!.path).toBe(`/api/admin/candidates/${detailId}/${route}`)
    expect(api.writes()[0]!.body).toEqual({ reason: ' Phone is missing ' })
  })

  it('rejects a reason over 1000 characters before calling the API', async () => {
    const api = await open('PendingReview')

    click('Reject')
    const dialog = within(await screen.findByRole('dialog', { name: 'Reject candidate' }))
    fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: 'x'.repeat(1001) } })
    fireEvent.click(dialog.getByRole('button', { name: 'Reject' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('Reason must be at most 1000 characters.')
    expect(api.writes()).toHaveLength(0)

    fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: 'x'.repeat(1000) } })
    fireEvent.click(dialog.getByRole('button', { name: 'Reject' }))
    await waitFor(() => expect(api.writes()).toHaveLength(1))
  })

  it('keeps the dialog open and shows the 409 message', async () => {
    await open('PendingReview', () => ({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['The candidate is not pending review.'] } },
    }))

    click('Request changes')
    const dialog = within(await screen.findByRole('dialog', { name: 'Request changes' }))
    fireEvent.change(dialog.getByLabelText('Reason'), { target: { value: 'Fix it' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Request changes' }))

    expect((await dialog.findByText('The candidate is not pending review.')).getAttribute('role')).toBe('alert')
    expect(screen.getByRole('dialog')).toBeTruthy()
  })

  it('cancels without calling the API', async () => {
    const api = await open('PendingReview')

    click('Reject')
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()).toHaveLength(0)
  })
})

describe('regenerate link', () => {
  const issued = {
    candidate: detailOf(),
    submissionUrl: 'https://example.test/apply/new-token',
    expiresAt: '2026-12-10T00:00:00Z',
    emailSent: true,
  }

  it.each<[CandidateStatus]>([['Draft'], ['ChangesRequested']])('issues a link once, with the email option, from %s', async (status) => {
    const api = await open(status, () => ({ status: 200, body: issued }))

    click('Regenerate link')
    const dialog = within(await screen.findByRole('dialog', { name: 'Regenerate link' }))
    fireEvent.click(dialog.getByLabelText('Send the link by email'))
    fireEvent.click(dialog.getByRole('button', { name: 'Regenerate link' }))

    const shown = within(await screen.findByRole('dialog', { name: 'New submission link' }))
    expect((shown.getByLabelText('Submission link') as HTMLInputElement).value).toBe(issued.submissionUrl)
    expect(shown.getByText('The link was sent to the candidate by email.')).toBeTruthy()
    expect(api.writes()[0]!.path).toBe(`/api/admin/candidates/${detailId}/link`)
    expect(api.writes()[0]!.body).toEqual({ sendEmail: true })

    fireEvent.click(shown.getByRole('button', { name: 'Done' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    click('Regenerate link')
    expect(within(await screen.findByRole('dialog')).queryByLabelText('Submission link')).toBeNull()
  })

  it('sends without email by default and shows a failure', async () => {
    const api = await open('Draft', () => ({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['The link can only be regenerated for a draft.'] } },
    }))

    click('Regenerate link')
    const dialog = within(await screen.findByRole('dialog'))
    fireEvent.click(dialog.getByRole('button', { name: 'Regenerate link' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('The link can only be regenerated for a draft.')
    expect(api.writes()[0]!.body).toEqual({ sendEmail: false })
  })
})

describe('convert', () => {
  it('asks for confirmation, converts and shows the converted state', async () => {
    const api = await open('Approved', () => {
      api.set(detailOf({ status: 'Approved', convertedEmployeeId: 'emp-9' }))
      return { status: 201, body: { id: 'emp-9' } }
    })

    click('Convert to employee')
    const dialog = within(await screen.findByRole('dialog', { name: 'Convert to employee' }))
    expect(api.writes()).toHaveLength(0)
    fireEvent.click(dialog.getByRole('button', { name: 'Convert to employee' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(await screen.findByText(/This candidate is now an employee/)).toBeTruthy()
    expect(screen.getByRole('link', { name: 'View employee' }).getAttribute('href')).toBe('/employees/emp-9')
    expect(screen.queryByRole('button', { name: 'Convert to employee' })).toBeNull()
    expect(api.writes()[0]!.path).toBe(`/api/admin/candidates/${detailId}/convert`)
  })

  it('shows the 409 message inside the dialog', async () => {
    await open('Approved', () => ({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['The candidate has already been converted to an employee.'] } },
    }))

    click('Convert to employee')
    const dialog = within(await screen.findByRole('dialog'))
    fireEvent.click(dialog.getByRole('button', { name: 'Convert to employee' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('The candidate has already been converted to an employee.')
  })
})

describe('convert refreshes the employee list', () => {
  it('invalidates the employees queries as well as the candidates', async () => {
    const invalidate = vi.spyOn(QueryClient.prototype, 'invalidateQueries')
    const api = await open('Approved', () => {
      api.set(detailOf({ status: 'Approved', convertedEmployeeId: 'emp-9' }))
      return { status: 201, body: { id: 'emp-9' } }
    })

    click('Convert to employee')
    fireEvent.click(within(await screen.findByRole('dialog', { name: 'Convert to employee' })).getByRole('button', { name: 'Convert to employee' }))

    await waitFor(() => expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toContainEqual(['employees']))
    invalidate.mockRestore()
  })
})
