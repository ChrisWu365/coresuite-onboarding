import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { defaultTemplate, mockTemplateApi as setup, problem } from '@/test/email-templates'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const type = (el: HTMLElement, value: string) => fireEvent.change(el, { target: { value } })

describe('AC-08.6 preview and AC-08.11 test email', () => {
  it('shows the server-rendered preview of the unsaved draft', async () => {
    const calls = setup(() => ({ status: 200, body: { subject: 'Hi Sample', body: 'Hello Sample,\n\nGo' } }))
    renderApp('/app/email-templates/Invitation')

    type(await screen.findByLabelText('Body'), 'draft {{Link}}')
    fireEvent.click(screen.getByRole('button', { name: 'Preview' }))

    expect(await screen.findByText('Hi Sample')).toBeTruthy()
    expect(screen.getByText(/Hello Sample,/)).toBeTruthy()
    expect(calls[0]).toEqual({
      method: 'POST',
      path: '/api/admin/email-templates/Invitation/preview',
      body: { subject: 'Please complete your candidate details', body: 'draft {{Link}}' },
    })
  })

  it('hides the preview as soon as the draft is edited', async () => {
    setup(() => ({ status: 200, body: { subject: 'Hi Sample', body: 'Rendered body' } }))
    renderApp('/app/email-templates/Invitation')

    type(await screen.findByLabelText('Body'), 'draft {{Link}}')
    fireEvent.click(screen.getByRole('button', { name: 'Preview' }))
    expect(await screen.findByText('Rendered body')).toBeTruthy()

    type(screen.getByLabelText('Body'), 'draft two {{Link}}')
    expect(screen.queryByText('Rendered body')).toBeNull()
  })

  it('shows preview validation errors on the fields', async () => {
    setup(() => ({ status: 400, body: problem({ body: ['The body must contain {{Link}}.'] }) }))
    renderApp('/app/email-templates/Invitation')

    fireEvent.click(await screen.findByRole('button', { name: 'Preview' }))

    expect(await screen.findByText('The body must contain {{Link}}.')).toBeTruthy()
  })

  it('previews the default layout without a subject', async () => {
    setup(() => ({ status: 200, body: { subject: null, body: 'Hello Sample,' } }), defaultTemplate)
    renderApp('/app/email-templates/Default')

    fireEvent.click(await screen.findByRole('button', { name: 'Preview' }))

    expect(await screen.findByText('Hello Sample,')).toBeTruthy()
  })

  it('AC-08.11 asks first, then sends the test email and shows the address', async () => {
    const calls = setup(() => ({ status: 200, body: { sentTo: 'admin@example.com' } }))
    renderApp('/app/email-templates/Invitation')

    fireEvent.click(await screen.findByRole('button', { name: 'Send me a test email' }))
    expect(calls).toHaveLength(0)
    fireEvent.click(screen.getByRole('button', { name: 'Send test email' }))

    expect((await screen.findByRole('status')).textContent).toBe('Test email sent to admin@example.com.')
    expect(calls[0]?.path).toBe('/api/admin/email-templates/Invitation/test-email')
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('AC-08.11 shows the 502 message in the dialog', async () => {
    setup(() => ({ status: 502, body: { title: 'Bad Gateway', detail: 'The test email could not be sent.' } }))
    renderApp('/app/email-templates/Invitation')

    fireEvent.click(await screen.findByRole('button', { name: 'Send me a test email' }))
    fireEvent.click(screen.getByRole('button', { name: 'Send test email' }))

    expect((await screen.findByRole('alert')).textContent).toBe('The test email could not be sent.')
    expect(screen.getByRole('dialog')).toBeTruthy()
  })

  it('AC-08.11 moves a 400 on the test email to the fields and closes the dialog', async () => {
    setup(() => ({ status: 400, body: problem({ body: ['The body must contain {{Link}}.'] }) }))
    renderApp('/app/email-templates/Invitation')

    fireEvent.click(await screen.findByRole('button', { name: 'Send me a test email' }))
    fireEvent.click(screen.getByRole('button', { name: 'Send test email' }))

    expect(await screen.findByText('The body must contain {{Link}}.')).toBeTruthy()
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('AC-08.11 cancelling the test email dialog sends nothing', async () => {
    const calls = setup(() => ({ status: 200 }))
    renderApp('/app/email-templates/Invitation')

    fireEvent.click(await screen.findByRole('button', { name: 'Send me a test email' }))
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('dialog')).toBeNull()
    expect(calls).toHaveLength(0)
  })
})

