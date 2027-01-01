import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { SubmissionLinkPanel } from './submission-link-panel'

const link = { submissionUrl: 'https://example.test/onboard/abc123', expiresAt: '2026-12-10T00:00:00Z', email: 'Sent' as const, emailProblem: null }

function stubClipboard(writeText: () => Promise<void>) {
  const spy = vi.fn(writeText)
  Object.defineProperty(navigator, 'clipboard', { value: { writeText: spy }, configurable: true })
  return spy
}

afterEach(() => {
  Reflect.deleteProperty(navigator, 'clipboard')
})

describe('SubmissionLinkPanel', () => {
  it('shows the link, its expiry in NZ time and the one-time warning', () => {
    render(<SubmissionLinkPanel link={link} to="ada@example.com" />)

    expect(screen.getByLabelText<HTMLInputElement>('Submission link').value).toBe(link.submissionUrl)
    expect(screen.getByText('Expires 10 Dec 2026, 1:00 pm (NZ time).')).toBeTruthy()
    expect(screen.getByRole('note').textContent).toContain('cannot be shown again')
    expect(screen.getByRole('note').textContent).toContain('the previous link no longer works')
  })

  it('says the email was sent', () => {
    render(<SubmissionLinkPanel link={link} to="ada@example.com" />)

    expect(screen.getByText('The link was sent to ada@example.com.')).toBeTruthy()
  })

  it('AC-46.24 says no email was sent by choice, so the admin shares the link', () => {
    render(<SubmissionLinkPanel link={{ ...link, email: 'NotRequested' }} to="ada@example.com" />)

    expect(screen.getByText('No email was sent, because you chose not to')).toBeTruthy()
    expect(screen.getByText('Copy the link and give it to the candidate yourself.')).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('AC-46.24 a failed email is an error that says to copy the link', () => {
    render(<SubmissionLinkPanel link={{ ...link, email: 'Failed', emailProblem: 'Email is not set up on this server.' }} to="ada@example.com" />)

    expect(screen.getByRole('alert').textContent).toContain('The email could not be sent')
    expect(screen.getByRole('alert').textContent).toContain('Email is not set up on this server.')
    expect(screen.getByRole('alert').textContent).toContain('Copy the link')
    expect(screen.getByLabelText('Submission link')).toBeTruthy()
  })

  it('copies the link to the clipboard', async () => {
    const writeText = stubClipboard(() => Promise.resolve())
    render(<SubmissionLinkPanel link={link} to="ada@example.com" />)

    fireEvent.click(screen.getByRole('button', { name: 'Copy link' }))

    expect(await screen.findByRole('button', { name: 'Copied' })).toBeTruthy()
    expect(writeText).toHaveBeenCalledWith(link.submissionUrl)
  })

  it('asks for a manual copy when the clipboard is refused', async () => {
    stubClipboard(() => Promise.reject(new Error('denied')))
    render(<SubmissionLinkPanel link={link} to="ada@example.com" />)

    fireEvent.click(screen.getByRole('button', { name: 'Copy link' }))

    await waitFor(() => expect(screen.getByRole('alert').textContent).toContain('copy it manually'))
    expect(screen.getByRole('button', { name: 'Copy link' })).toBeTruthy()
  })

  it('selects the whole link when the field is focused', () => {
    render(<SubmissionLinkPanel link={link} to="ada@example.com" />)
    const input = screen.getByLabelText<HTMLInputElement>('Submission link')
    const select = vi.spyOn(input, 'select')

    fireEvent.focus(input)

    expect(select).toHaveBeenCalled()
  })
})

describe('SubmissionLinkPanel without a link (AC-31.23)', () => {
  const hidden = { ...link, submissionUrl: null }

  it('says the link went to the candidate by email and shows no link, input or Copy button', () => {
    render(<SubmissionLinkPanel link={hidden} to="ada@example.com" />)

    expect(screen.getByText('Email sent')).toBeTruthy()
    expect(screen.getByText(/The link is not shown here because it opens details you do not have access to/)).toBeTruthy()
    expect(screen.queryByLabelText('Submission link')).toBeNull()
    expect(screen.queryByRole('button', { name: 'Copy link' })).toBeNull()
    expect(screen.queryByRole('note')).toBeNull()
  })

  it('AC-46.24 says sending failed and a colleague with full access must make a new link', () => {
    render(<SubmissionLinkPanel link={{ ...hidden, email: 'Failed' }} to="ada@example.com" />)

    expect(screen.getByRole('alert').textContent).toContain('The email could not be sent')
    expect(screen.getByRole('alert').textContent).toContain('the old link no longer works')
    expect(screen.getByRole('alert').textContent).toContain('Ask a colleague with full access to make a new link.')
  })
})
