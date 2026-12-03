import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { SubmissionLinkPanel } from './submission-link-panel'

const link = { submissionUrl: 'https://example.test/apply/abc123', expiresAt: '2026-12-10T00:00:00Z', emailSent: true }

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
    render(<SubmissionLinkPanel link={link} />)

    expect((screen.getByLabelText('Submission link') as HTMLInputElement).value).toBe(link.submissionUrl)
    expect(screen.getByText('Expires 10 Dec 2026, 1:00 pm (NZ time).')).toBeTruthy()
    expect(screen.getByRole('note').textContent).toContain('cannot be shown again')
    expect(screen.getByRole('note').textContent).toContain('regenerate')
  })

  it('says the email was sent', () => {
    render(<SubmissionLinkPanel link={link} />)

    expect(screen.getByText('The link was sent to the candidate by email.')).toBeTruthy()
  })

  it('says no email was sent so the admin shares the link', () => {
    render(<SubmissionLinkPanel link={{ ...link, emailSent: false }} />)

    expect(screen.getByText('No email was sent. Share the link with the candidate yourself.')).toBeTruthy()
  })

  it('copies the link to the clipboard', async () => {
    const writeText = stubClipboard(() => Promise.resolve())
    render(<SubmissionLinkPanel link={link} />)

    fireEvent.click(screen.getByRole('button', { name: 'Copy link' }))

    expect(await screen.findByRole('button', { name: 'Copied' })).toBeTruthy()
    expect(writeText).toHaveBeenCalledWith(link.submissionUrl)
  })

  it('asks for a manual copy when the clipboard is refused', async () => {
    stubClipboard(() => Promise.reject(new Error('denied')))
    render(<SubmissionLinkPanel link={link} />)

    fireEvent.click(screen.getByRole('button', { name: 'Copy link' }))

    await waitFor(() => expect(screen.getByRole('alert').textContent).toContain('copy it manually'))
    expect(screen.getByRole('button', { name: 'Copy link' })).toBeTruthy()
  })

  it('selects the whole link when the field is focused', () => {
    render(<SubmissionLinkPanel link={link} />)
    const input = screen.getByLabelText('Submission link') as HTMLInputElement
    const select = vi.spyOn(input, 'select')

    fireEvent.focus(input)

    expect(select).toHaveBeenCalled()
  })
})
