import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { fill, submit } from '@/test/candidate-form'
import { issuedLink, openNewCandidate, serve } from '@/test/candidates'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('New candidate sheet', () => {
  it('AC-22.14 groups the fields in Candidate and Offer sections, then the review and email choices', async () => {
    serve([])
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()

    const candidate = within(sheet.getByRole('group', { name: 'Candidate' }))
    expect(candidate.getByLabelText('Preferred name')).toBeTruthy()
    expect(candidate.getByLabelText('Email')).toBeTruthy()
    // Only the optional field says so.
    expect(candidate.getByLabelText('Mobile phone (optional)')).toBeTruthy()
    const offer = within(sheet.getByRole('group', { name: 'Offer' }))
    expect(offer.getByLabelText('Job role')).toBeTruthy()
    expect(offer.getByLabelText('Pay rate (NZD per hour)')).toBeTruthy()
    expect(offer.getByLabelText('Start date')).toBeTruthy()
    expect(await offer.findByLabelText('Contract template')).toBeTruthy()
    expect(sheet.getByLabelText('Review the details before the agreement is generated')).toBeTruthy()
    expect(sheet.getByLabelText('Send the link by email')).toBeTruthy()
  })

  it('AC-22.14 becomes "Candidate created" with the link, Copy link, the NZ expiry and Done as the only button', async () => {
    serve([], () => ({ status: 201, body: { ...issuedLink, emailSent: false } }))
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()
    await sheet.findByLabelText('Contract template')

    fill(sheet)
    submit(sheet)

    const created = within(await screen.findByRole('dialog', { name: 'Candidate created' }))
    expect(created.getByLabelText<HTMLInputElement>('Submission link').value).toBe(issuedLink.submissionUrl)
    expect(created.getByRole('button', { name: 'Copy link' })).toBeTruthy()
    expect(created.getByText(/^Expires 10 Dec 2026, 1:00\spm \(NZ time\)\.$/)).toBeTruthy()
    expect(created.getByText('No email was sent. Share the link with the candidate yourself.')).toBeTruthy()
    expect(created.getByRole('note').textContent).toContain('cannot be shown again')
    // Done is the only action of the footer: Cancel and Create are gone.
    expect(created.queryByRole('button', { name: 'Cancel' })).toBeNull()
    expect(created.queryByRole('button', { name: 'Create candidate' })).toBeNull()
    fireEvent.click(created.getByRole('button', { name: 'Done' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })
})
