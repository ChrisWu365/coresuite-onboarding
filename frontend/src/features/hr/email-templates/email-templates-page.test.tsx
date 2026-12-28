import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { defaultTemplate, templateOf } from '@/test/email-templates'
import { mockApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('AC-08.2 email template list', () => {
  it('AC-24.11 lists name, subject or a dash, and predefined or the last edit', async () => {
    const edited = templateOf({
      key: 'HsNotification',
      name: 'H&S notification',
      subject: 'Your health and safety documents',
      editedAt: '2026-12-05T23:30:00Z',
      editedByEmail: 'boss@example.com',
    })
    mockApi(() => ({ status: 200, body: [templateOf(), edited, defaultTemplate] }))
    renderApp('/app/email-templates')

    const invitation = within(await screen.findByRole('row', { name: /Candidate invitation/ }))
    expect(invitation.getByText('Please complete your candidate details')).toBeTruthy()
    expect(invitation.getByText('Predefined')).toBeTruthy()
    expect(invitation.getByRole('link', { name: 'Candidate invitation' }).getAttribute('href')).toBe('/app/email-templates/Invitation')
    const hs = within(screen.getByRole('row', { name: /H&S notification/ }))
    expect(hs.getByText(/6 Dec 2026, 12:30/)).toBeTruthy()
    expect(hs.getByText(/boss@example.com/)).toBeTruthy()
    const layout = within(screen.getByRole('row', { name: /Default layout/ }))
    expect(layout.getByText('—')).toBeTruthy()
    // AC-24.11: the default layout says what it is for.
    expect(layout.getByText('Layout around every email')).toBeTruthy()
    expect(invitation.queryByText('Layout around every email')).toBeNull()
  })

  it('shows a loading state, then the empty state', async () => {
    mockApi(() => ({ status: 200, body: [] }))
    renderApp('/app/email-templates')
    expect(await screen.findByText('Loading the email templates…')).toBeTruthy()
    expect(await screen.findByText('No email templates.')).toBeTruthy()
  })

  it('shows an error with Retry that loads the list again', async () => {
    let fail = true
    mockApi(() => (fail ? { status: 500 } : { status: 200, body: [templateOf()] }))
    renderApp('/app/email-templates')

    expect((await screen.findByRole('alert')).textContent).toBe('Could not load the email templates.')
    fail = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByText('Candidate invitation')).toBeTruthy()
  })

  it('has a navigation entry', async () => {
    mockApi(() => ({ status: 200, body: [] }))
    renderApp('/app/email-templates')
    const link = await screen.findByRole('link', { name: 'Email templates' })
    expect(link.getAttribute('href')).toBe('/app/email-templates')
  })
})
