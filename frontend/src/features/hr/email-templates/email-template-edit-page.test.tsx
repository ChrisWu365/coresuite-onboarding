import { fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { defaultTemplate, mockTemplateApi as setup, problem, templateOf } from '@/test/email-templates'
import { mockApi, renderApp } from '@/test/render-app'
import { discard, keepEditing } from '@/test/unsaved'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const type = (el: HTMLElement, value: string) => fireEvent.change(el, { target: { value } })
const bodyBox = () => screen.getByLabelText<HTMLTextAreaElement>('Body')

describe('AC-24.12 edit page layout', () => {
  it('AC-24.12 shows the Content card beside a Preview card that first asks for a click, with Reset as a ghost button', async () => {
    setup(() => ({ status: 500 }))
    renderApp('/app/email-templates/Invitation')

    await screen.findByLabelText('Subject')
    expect(screen.getByRole('heading', { name: 'Content' })).toBeTruthy()
    const preview = screen.getByRole('region', { name: 'Preview' })
    expect(preview.textContent).toContain('Sample data · nothing is sent')
    expect(preview.textContent).toContain('Click Preview to see how this email reads with sample data.')
    expect(screen.getByRole('button', { name: 'Reset to predefined' }).getAttribute('data-variant')).toBe('ghost')
    expect(screen.getByText('{{Link}}').textContent).toContain('required')
  })

  it('AC-24.12 shows the header line with the edit date and editor', async () => {
    setup(() => ({ status: 500 }), templateOf({ editedAt: '2026-12-05T23:30:00Z', editedByEmail: 'boss@example.com' }))
    renderApp('/app/email-templates/Invitation')

    expect(await screen.findByText(/^Edited 6 Dec 2026, 12:30 pm by boss@example.com$/)).toBeTruthy()
    expect(screen.queryByText('Predefined wording')).toBeNull()
  })
})

describe('AC-08.3 edit page', () => {
  it('shows subject, body, and the allowed placeholders with the required ones marked', async () => {
    setup(() => ({ status: 500 }))
    renderApp('/app/email-templates/Invitation')

    expect((await screen.findByLabelText<HTMLInputElement>('Subject')).value).toBe('Please complete your candidate details')
    expect(bodyBox().value).toBe('Please open {{Link}} before {{ExpiresAt}}.')
    expect(screen.getByText('{{Name}}')).toBeTruthy()
    expect(screen.getByText('{{Link}}').textContent).toContain('required')
    expect(screen.getByText('{{Position}}').textContent).not.toContain('required')
    expect(screen.getByText('Predefined wording')).toBeTruthy()
  })

  it('hides the subject for the default layout and saves it without one', async () => {
    const calls = setup(() => ({ status: 200, body: defaultTemplate }), defaultTemplate)
    renderApp('/app/email-templates/Default')

    await screen.findByLabelText('Body')
    expect(screen.queryByLabelText('Subject')).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(calls).toHaveLength(1))
    expect(calls[0]).toEqual({
      method: 'PUT',
      path: '/api/admin/email-templates/Default',
      body: { subject: null, body: 'Hello {{Name}},\n\n{{Content}}', version: 7 },
    })
  })

  it('saves the edit with the loaded version and shows the new last edit', async () => {
    const saved = templateOf({ body: 'New {{Link}}', version: 8, editedAt: '2026-12-05T23:30:00Z', editedByEmail: 'me@example.com' })
    const calls = setup(() => ({ status: 200, body: saved }))
    renderApp('/app/email-templates/Invitation')

    type(await screen.findByLabelText('Body'), 'New {{Link}}')
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect((await screen.findByRole('status')).textContent).toBe('Template saved.')
    expect(calls[0]?.body).toEqual({ subject: 'Please complete your candidate details', body: 'New {{Link}}', version: 7 })
    expect(screen.getByText(/by me@example.com/)).toBeTruthy()
  })

  it('validates before calling the server', async () => {
    const calls = setup(() => ({ status: 200 }))
    renderApp('/app/email-templates/Invitation')

    type(await screen.findByLabelText('Subject'), '  ')
    type(bodyBox(), '')
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('The subject is required.')).toBeTruthy()
    expect(screen.getByText('The body is required.')).toBeTruthy()
    expect(calls).toHaveLength(0)
  })

  it('puts server field errors on the fields', async () => {
    setup(() => ({ status: 400, body: problem({ body: ['The body must contain {{Link}}.'], subject: ['Unknown placeholder {{Foo}}.'] }) }))
    renderApp('/app/email-templates/Invitation')

    type(await screen.findByLabelText('Body'), 'no link')
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('The body must contain {{Link}}.')).toBeTruthy()
    expect(screen.getByText('Unknown placeholder {{Foo}}.')).toBeTruthy()
  })

  it('shows an unmapped server error on the form', async () => {
    setup(() => ({ status: 500, body: { title: 'Boom' } }))
    renderApp('/app/email-templates/Invitation')

    fireEvent.click(await screen.findByRole('button', { name: 'Save' }))

    expect((await screen.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
  })

  it('AC-08.8 on a 409 says it was changed by someone else and Reload shows the stored version', async () => {
    let stored = templateOf()
    const calls: { method: string; path: string; body: unknown }[] = []
    mockApi((method, url, body) => {
      if (method === 'GET') return { status: 200, body: stored }
      calls.push({ method, path: url.pathname, body })
      return { status: 409, body: problem({ version: ['stale'] }) }
    })
    renderApp('/app/email-templates/Invitation')

    type(await screen.findByLabelText('Body'), 'mine {{Link}}')
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    expect((await screen.findByText(/changed by someone else/)).textContent).toContain('Reload')

    stored = templateOf({ body: 'theirs {{Link}}', version: 9 })
    fireEvent.click(screen.getByRole('button', { name: 'Reload' }))
    // AC-48.17: replacing the typed text asks first; Keep editing keeps it.
    await keepEditing()
    expect(bodyBox().value).toBe('mine {{Link}}')
    fireEvent.click(screen.getByRole('button', { name: 'Reload' }))
    await discard()
    await waitFor(() => expect(bodyBox().value).toBe('theirs {{Link}}'))
    expect(screen.queryByText(/changed by someone else/)).toBeNull()
  })
})

describe('AC-08.7 reset', () => {
  const edited = templateOf({ body: 'Edited {{Link}}', editedAt: '2026-12-05T23:30:00Z', editedByEmail: 'me@example.com' })

  it('confirms, restores the predefined wording and shows it in the form', async () => {
    const calls = setup(() => ({ status: 200, body: templateOf({ version: 8 }) }), edited)
    renderApp('/app/email-templates/Invitation')

    fireEvent.click(await screen.findByRole('button', { name: 'Reset to predefined' }))
    expect(calls).toHaveLength(0)
    fireEvent.click(screen.getByRole('button', { name: 'Reset' }))

    expect((await screen.findByRole('status')).textContent).toBe('Template reset to the predefined wording.')
    expect(bodyBox().value).toBe('Please open {{Link}} before {{ExpiresAt}}.')
    expect(screen.getByText('Predefined wording')).toBeTruthy()
    expect(calls[0]?.path).toBe('/api/admin/email-templates/Invitation/reset')
  })

  it('keeps a failed reset inside the dialog', async () => {
    setup(() => ({ status: 500, body: { title: 'Boom' } }), edited)
    renderApp('/app/email-templates/Invitation')

    fireEvent.click(await screen.findByRole('button', { name: 'Reset to predefined' }))
    fireEvent.click(screen.getByRole('button', { name: 'Reset' }))

    expect((await screen.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
    expect(screen.getByRole('dialog')).toBeTruthy()
  })
})

describe('edit page load states', () => {
  it('shows loading, then Retry on a server error', async () => {
    let fail = true
    mockApi(() => (fail ? { status: 500 } : { status: 200, body: templateOf() }))
    renderApp('/app/email-templates/Invitation')

    expect(await screen.findByText('Loading…')).toBeTruthy()
    expect((await screen.findByRole('alert')).textContent).toBe('Could not load the email template.')
    fail = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByLabelText('Body')).toBeTruthy()
  })

  it('shows not found without Retry for an unknown key', async () => {
    mockApi(() => ({ status: 404, body: { title: 'Not Found' } }))
    renderApp('/app/email-templates/Nope')

    expect((await screen.findByRole('alert')).textContent).toBe('Email template not found')
    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
  })
})
