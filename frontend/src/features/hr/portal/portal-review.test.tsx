import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { completeForm, serveWizard, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const submitted = { status: 200, body: { status: 'PendingReview', submittedAt: '2026-12-03T01:00:00Z' } }
// AC-25.7: the upload form is revealed by "Add a document".
const addDocument = () => fireEvent.click(screen.getByRole('button', { name: 'Add a document' }))
const submitButton = () => screen.getByRole('button', { name: 'Submit my details' })

async function open(extra: Parameters<typeof serveWizard>[1] = {}) {
  const wizard = serveWizard(completeForm, extra)
  renderApp(`/onboard/${token}`)
  await screen.findByText('Review your details')
  return wizard
}

describe('the review step', () => {
  it('AC-25.7 lists the uploaded files with their type (no table) and offers Add a document above Submit, Back last', async () => {
    await open()

    const documents = within(screen.getByRole('region', { name: 'Documents' }))
    expect(documents.getByText('visa.pdf')).toBeTruthy()
    expect(screen.queryByRole('table')).toBeNull()
    const buttons = screen.getAllByRole('button').map((button) => button.textContent)
    expect(buttons.indexOf('Add a document')).toBeLessThan(buttons.indexOf('Submit my details'))
    expect(buttons.indexOf('Submit my details')).toBeLessThan(buttons.indexOf('Back'))
  })

  it('AC-10.7 shows every saved answer in groups, without the admin flags', async () => {
    await open()

    const identity = within(screen.getByRole('region', { name: 'Identity' }))
    expect(identity.getByText('Augusta')).toBeTruthy()
    expect(within(screen.getByRole('region', { name: 'Tax and bank' })).getByText('049091850')).toBeTruthy()
    expect(within(screen.getByRole('region', { name: 'Health declarations' })).getByText('Peanuts')).toBeTruthy()
    expect(screen.queryByText('Needs follow-up')).toBeNull()
  })

  it('AC-28.8 the candidate\'s own review shows IRD, bank account, date of birth and health in full, with no Show or Hide button', async () => {
    await open()

    expect(within(screen.getByRole('region', { name: 'Tax and bank' })).getByText('12-3456-7890123-000')).toBeTruthy()
    expect(within(screen.getByRole('region', { name: 'Identity' })).getByText('2 Apr 1990')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /^(Show|Hide) / })).toBeNull()
  })

  it('AC-10.7 submits without a body and shows the confirmation', async () => {
    const wizard = await open({ submit: () => submitted })

    fireEvent.click(submitButton())

    expect(await screen.findByRole('heading', { name: 'Thank you, your details have been submitted' })).toBeTruthy()
    const post = wizard.calls.find((call) => call.path.endsWith('/submit'))!
    expect(post.method).toBe('POST')
    expect(post.body).toBeUndefined()
    expect(screen.queryByText('Review your details')).toBeNull()
  })

  it('AC-10.18 sends one request for a double click', async () => {
    const wizard = await open({ submit: () => submitted })

    const button = submitButton()
    fireEvent.click(button)
    fireEvent.click(button)

    await screen.findByRole('heading', { name: 'Thank you, your details have been submitted' })
    expect(wizard.calls.filter((call) => call.path.endsWith('/submit'))).toHaveLength(1)
  })

  it('AC-10.7 names the missing field, offers the step that owns it, and the status stays', async () => {
    await open({ submit: () => ({ status: 400, body: { errors: { rightToWorkDocument: ['Upload a proof of your right to work.'] } } }) })

    fireEvent.click(submitButton())

    const alert = await screen.findByRole('alert')
    expect(alert.textContent).toContain('Upload a proof of your right to work.')
    fireEvent.click(within(alert).getByRole('button', { name: 'Go to right to work' }))
    expect(await screen.findByLabelText('Right to work status')).toBeTruthy()
    expect(screen.getByText(/^Step 2 of 5:/)).toBeTruthy()
  })

  it('AC-13.9 shows the converter failure (502) and lets the candidate submit again', async () => {
    let failing = true
    await open({
      submit: () =>
        failing
          ? { status: 502, body: { title: 'Bad Gateway', detail: 'The agreement could not be generated. Please try again.' } }
          : submitted,
    })

    fireEvent.click(submitButton())

    expect((await screen.findByRole('alert')).textContent).toBe('The agreement could not be generated. Please try again.')
    failing = false
    fireEvent.click(submitButton())
    expect(await screen.findByRole('heading', { name: 'Thank you, your details have been submitted' })).toBeTruthy()
  })

  it('AC-10.7 shows an error that names no known field without a way to jump', async () => {
    await open({ submit: () => ({ status: 500 }) })

    fireEvent.click(submitButton())

    expect((await screen.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
    expect(screen.queryByRole('button', { name: /^Go to/ })).toBeNull()
    expect(submitButton().hasAttribute('disabled')).toBe(false)
  })

  it.each([
    [403, 'expired', 'Link expired for your security'],
    [403, 'locked', 'Your details have already been submitted'],
    [404, undefined, 'This link is not valid'],
  ])('AC-10.6 swaps in the state page when submitting gets %s %s', async (status, reason, title) => {
    await open({ submit: () => ({ status, body: { title: 'x', reason } }) })

    fireEvent.click(submitButton())

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
  })

  it('AC-10.6 swaps in the state page when an extra document upload gets 403 locked', async () => {
    await open({ upload: () => ({ status: 403, body: { reason: 'locked' } }) })
    addDocument()
    fireEvent.change(screen.getByLabelText('PDF file'), { target: { files: [new File(['%PDF-1.4'], 'cert.pdf', { type: 'application/pdf' })] } })

    fireEvent.click(screen.getByRole('button', { name: 'Upload' }))

    expect(await screen.findByRole('heading', { name: 'Your details have already been submitted' })).toBeTruthy()
  })

  it('AC-02.38 shows the fixed too-many-attempts message when the submit gets 429, and not the server detail', async () => {
    await open({ submit: () => ({ status: 429, body: { title: 'Too Many Requests', detail: 'Rate limit exceeded for this client.' } }) })

    fireEvent.click(submitButton())

    expect((await screen.findByRole('alert')).textContent).toBe('Too many attempts. Please wait a minute and try again.')
    expect(screen.queryByText(/Rate limit exceeded/)).toBeNull()
  })

  it('AC-02.38 shows the fixed message when the extra upload gets 429, and not the server detail', async () => {
    await open({ upload: () => ({ status: 429, body: { title: 'Too Many Requests', detail: 'Rate limit exceeded for this client.' } }) })
    addDocument()
    fireEvent.change(screen.getByLabelText('PDF file'), { target: { files: [new File(['%PDF-1.4'], 'cert.pdf', { type: 'application/pdf' })] } })

    fireEvent.click(screen.getByRole('button', { name: 'Upload' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Too many attempts. Please wait a minute and try again.')
    expect(screen.queryByText(/Rate limit exceeded/)).toBeNull()
  })

  it('AC-25.7 offers only the four candidate types and says a type is replaced, once "Add a document" is pressed', async () => {
    await open()
    expect(screen.queryByLabelText('Document type')).toBeNull()
    addDocument()

    expect(within(screen.getByLabelText('Document type')).getAllByRole('option').map((option) => option.textContent)).toEqual([
      'Candidate documents',
      'ID documents',
      'Qualifications',
      'Other',
    ])
    expect(screen.queryByRole('option', { name: 'Right to work proof' })).toBeNull()
    expect(screen.getByText(/replaces it/)).toBeTruthy()
  })

  it('refreshes the documents after an extra upload', async () => {
    const wizard = await open({ upload: () => ({ status: 201, body: completeForm.documents[0] }) })
    addDocument()
    fireEvent.change(screen.getByLabelText('PDF file'), { target: { files: [new File(['%PDF-1.4'], 'cert.pdf', { type: 'application/pdf' })] } })

    fireEvent.click(screen.getByRole('button', { name: 'Upload' }))

    await waitFor(() => expect(wizard.calls.filter((call) => call.method === 'GET')).toHaveLength(2))
  })

  it('goes Back to the health step', async () => {
    await open()

    fireEvent.click(screen.getByRole('button', { name: 'Back' }))

    expect(await screen.findByText('Health declarations')).toBeTruthy()
  })
})
