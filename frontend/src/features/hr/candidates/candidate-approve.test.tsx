import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { open } from '@/test/candidate-detail'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('approve & generate contract', () => {
  const approved = (over: Record<string, unknown> = {}) => ({
    candidate: detailOf({ status: 'ContractReady' }),
    submissionUrl: 'https://example.test/apply/continue-token',
    expiresAt: '2026-12-10T00:00:00Z',
    emailSent: true,
    ...over,
  })
  const approveButton = () => screen.getByRole('button', { name: 'Approve & Generate Contract' })

  it('AC-13.12 prefills the current pay rate, sends a changed rate and shows the new link once', async () => {
    const api = await open('PendingReview', () => ({ status: 200, body: approved({ emailSent: false }) }))

    fireEvent.click(approveButton())
    const dialog = within(await screen.findByRole('dialog', { name: 'Approve & Generate Contract' }))
    expect(dialog.getByLabelText<HTMLInputElement>('Pay rate (NZD per hour)').value).toBe('22.5')
    expect(dialog.queryByLabelText('Start date')).toBeNull()
    fireEvent.change(dialog.getByLabelText('Pay rate (NZD per hour)'), { target: { value: '25.75' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Approve & Generate Contract' }))

    const shown = within(await screen.findByRole('dialog', { name: 'Agreement generated' }))
    expect(shown.getByLabelText<HTMLInputElement>('Submission link').value).toBe('https://example.test/apply/continue-token')
    expect(shown.getByText('No email was sent. Share the link with the candidate yourself.')).toBeTruthy()
    expect(api.writes()[0]!.path).toBe(`/api/admin/candidates/${detailId}/approve`)
    expect(api.writes()[0]!.body).toEqual({ payRate: 25.75 })
    fireEvent.click(shown.getByRole('button', { name: 'Done' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  it('AC-13.12 says the email went out when it did', async () => {
    await open('PendingReview', () => ({ status: 200, body: approved() }))

    fireEvent.click(approveButton())
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Approve & Generate Contract' }))

    expect(await screen.findByText('The link was sent to the candidate by email.')).toBeTruthy()
  })

  it('AC-13.12 asks for the start date and the pay rate of a legacy candidate that has neither', async () => {
    const api = serveDetail(detailOf({ status: 'PendingReview', startDate: null, payRate: null }), () => ({ status: 200, body: approved() }))
    renderApp(`/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    fireEvent.click(approveButton())
    const dialog = within(await screen.findByRole('dialog'))
    fireEvent.click(dialog.getByRole('button', { name: 'Approve & Generate Contract' }))
    expect(await dialog.findByText('Pay rate is required.')).toBeTruthy()
    expect(dialog.getByText('Enter the start date.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)

    fireEvent.change(dialog.getByLabelText('Pay rate (NZD per hour)'), { target: { value: '24' } })
    fireEvent.change(dialog.getByLabelText('Start date'), { target: { value: '2026-12-21' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Approve & Generate Contract' }))

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toEqual({ payRate: 24, startDate: '2026-12-21' })
  })

  it('AC-13.12 refuses an invalid pay rate in the browser', async () => {
    const api = await open('PendingReview')

    fireEvent.click(approveButton())
    const dialog = within(await screen.findByRole('dialog'))
    fireEvent.change(dialog.getByLabelText('Pay rate (NZD per hour)'), { target: { value: '1.234' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Approve & Generate Contract' }))

    expect(await dialog.findByText('Enter the pay rate as a number with at most 2 decimals.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)
  })

  it('AC-13.13 keeps the dialog open and shows the converter failure (502)', async () => {
    await open('PendingReview', () => ({ status: 502, body: { title: 'Bad Gateway', detail: 'The agreement could not be generated. Please try again.' } }))

    fireEvent.click(approveButton())
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Approve & Generate Contract' }))

    expect((await within(screen.getByRole('dialog')).findByRole('alert')).textContent).toBe('The agreement could not be generated. Please try again.')
  })

  it('AC-13.15 shows the 409 message in the dialog and refetches the candidate', async () => {
    const api = await open('PendingReview', () => {
      api.set(detailOf({ status: 'ContractReady' }))
      return { status: 409, body: { title: 'Conflict', errors: { status: ['The candidate is not waiting for review.'] } } }
    })

    fireEvent.click(approveButton())
    fireEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Approve & Generate Contract' }))

    expect((await within(screen.getByRole('dialog')).findByRole('alert')).textContent).toBe('The candidate is not waiting for review.')
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Reject' })).toBeNull())
  })

  it('AC-13.5 has no Start review action any more', async () => {
    await open('DetailsSubmitted')

    expect(screen.queryByRole('button', { name: 'Start review' })).toBeNull()
  })
})
