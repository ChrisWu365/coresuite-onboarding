import { QueryClient } from '@tanstack/react-query'
import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { click, open } from '@/test/candidate-detail'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'
import type { CandidateStatus } from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('reason dialog', () => {
  it.each([
    ['Request changes', 'Request changes', 'request-changes'],
    ['Reject', 'Reject candidate', 'reject'],
  ])('%s needs a reason and sends it', async (name, title, route) => {
    const api = await open('PendingReview', () => {
      api.set(detailOf({ status: 'Invited' }))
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
    submissionUrl: 'https://example.test/onboard/new-token',
    expiresAt: '2026-12-10T00:00:00Z',
    emailSent: true,
    contractTemplate: null,
  }

  it.each<[CandidateStatus]>([['Invited'], ['ContractReady']])('issues a link once, with the email option, from %s', async (status) => {
    const api = await open(status, () => ({ status: 200, body: issued }))

    click('Regenerate link')
    const dialog = within(await screen.findByRole('dialog', { name: 'Regenerate link' }))
    fireEvent.click(dialog.getByLabelText('Send the link by email'))
    fireEvent.click(dialog.getByRole('button', { name: 'Regenerate link' }))

    const shown = within(await screen.findByRole('dialog', { name: 'New submission link' }))
    expect(shown.getByLabelText<HTMLInputElement>('Submission link').value).toBe(issued.submissionUrl)
    expect(shown.getByText('The link was sent to the candidate by email.')).toBeTruthy()
    expect(api.writes()[0]!.path).toBe(`/api/admin/candidates/${detailId}/link`)
    expect(api.writes()[0]!.body).toEqual({ sendEmail: true })

    fireEvent.click(shown.getByRole('button', { name: 'Done' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    click('Regenerate link')
    expect(within(await screen.findByRole('dialog')).queryByLabelText('Submission link')).toBeNull()
  })

  it('sends without email by default and shows a failure', async () => {
    const api = await open('Invited', () => ({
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

describe('activate worker', () => {
  async function openReady() {
    const api = serveDetail(detailOf({ status: 'ReadyForActivation' }), () => ({ status: 200, body: { id: 'emp-9' } }))
    const router = renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    return { api, router }
  }

  it('AC-17.2 AC-17.3 asks for confirmation, activates and opens the new employee', async () => {
    const { api, router } = await openReady()

    click('Activate worker')
    const dialog = within(await screen.findByRole('dialog', { name: 'Activate worker' }))
    expect(api.writes()).toHaveLength(0)
    fireEvent.click(dialog.getByRole('button', { name: 'Activate worker' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/app/employees/emp-9'))
    expect(api.writes()).toHaveLength(1)
    expect(api.writes()[0]!.path).toBe(`/api/admin/candidates/${detailId}/activate`)
  })

  it('Cancel closes the dialog without activating', async () => {
    const { api } = await openReady()

    click('Activate worker')
    const dialog = within(await screen.findByRole('dialog', { name: 'Activate worker' }))
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()).toHaveLength(0)
  })

  it.each([
    ['AC-17.9', 'The visa has expired, so the worker cannot be activated.'],
    ['AC-17.10', 'An employee with this email already exists.'],
    ['AC-17.8', 'The candidate is not ready for activation.'],
  ])('%s shows the 409 message inside the dialog and stays on the page', async (_ac, message) => {
    serveDetail(detailOf({ status: 'ReadyForActivation' }), () => ({ status: 409, body: { title: 'Conflict', errors: { status: [message] } } }))
    const router = renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    click('Activate worker')
    const dialog = within(await screen.findByRole('dialog', { name: 'Activate worker' }))
    fireEvent.click(dialog.getByRole('button', { name: 'Activate worker' }))

    expect((await dialog.findByRole('alert')).textContent).toBe(message)
    expect(router.state.location.pathname).toBe(`/app/candidates/${detailId}`)
  })

  it('shows a generic message when the failure has no server text', async () => {
    serveDetail(detailOf({ status: 'ReadyForActivation' }), () => ({ status: 500 }))
    renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    click('Activate worker')
    fireEvent.click(within(await screen.findByRole('dialog', { name: 'Activate worker' })).getByRole('button', { name: 'Activate worker' }))

    expect((await screen.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
  })

  it('refreshes the employee list as well as the candidates', async () => {
    const invalidate = vi.spyOn(QueryClient.prototype, 'invalidateQueries')
    await openReady()

    click('Activate worker')
    fireEvent.click(within(await screen.findByRole('dialog', { name: 'Activate worker' })).getByRole('button', { name: 'Activate worker' }))

    await waitFor(() => expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toContainEqual(['employees']))
    invalidate.mockRestore()
  })

  it.each<CandidateStatus>(['Invited', 'PendingReview', 'ContractReady', 'ContractSigned', 'Rejected'])('AC-17.2 does not offer it for %s', async (status) => {
    await open(status)

    expect(screen.queryByRole('button', { name: 'Activate worker' })).toBeNull()
  })

  it('AC-17.12 offers no Convert action any more', async () => {
    await open('ReadyForActivation')

    expect(screen.queryByRole('button', { name: /Convert/ })).toBeNull()
  })

  it('AC-17.15 does not offer it again once the candidate has an employee', async () => {
    await open('ReadyForActivation', undefined, 'emp-9')

    expect(screen.queryByRole('button', { name: 'Activate worker' })).toBeNull()
  })
})
