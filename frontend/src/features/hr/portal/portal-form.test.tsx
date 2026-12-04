import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { fill, fillAll, passport, portalForm, servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const submitted = { status: 'Submitted', submittedAt: '2026-12-03T01:00:00Z' }
const submitButton = () => screen.getByRole('button', { name: 'Submit my details' })

async function open(handlers: Parameters<typeof servePortal>[0] = {}, form = portalForm) {
  const calls = servePortal({ get: () => ({ status: 200, body: form }), ...handlers })
  renderApp(`/apply/${token}`)
  await screen.findByLabelText('Phone')
  return calls
}

describe('form validation', () => {
  it('rejects a date of birth that does not exist', async () => {
    const calls = await open()
    fillAll()
    // jsdom blanks an impossible value in a date input (as browsers do), so the field is made a text input to reach the schema.
    screen.getByLabelText<HTMLInputElement>('Date of birth').type = 'text'
    fill('Date of birth', '2026-02-30')

    fireEvent.click(submitButton())

    expect(await screen.findByText('Enter a valid date.')).toBeTruthy()
    expect(calls.filter((call) => call.method === 'POST')).toHaveLength(0)
  })

  it('requires every field and sends nothing', async () => {
    const calls = await open()

    fireEvent.click(submitButton())

    expect(await screen.findByText('Date of birth is required.')).toBeTruthy()
    for (const message of [
      'Phone is required.',
      'Address is required.',
      'Emergency contact name is required.',
      'Emergency contact phone is required.',
      'Emergency contact relationship is required.',
    ]) {
      expect(screen.getByText(message)).toBeTruthy()
    }
    expect(calls.filter((call) => call.method === 'POST')).toHaveLength(0)
  })

  it('rejects a date of birth that is today, in the future or more than 120 years ago', async () => {
    await open()
    fillAll()

    // The server compares against the UTC date.
    fill('Date of birth', new Date().toISOString().slice(0, 10))
    fireEvent.click(submitButton())
    expect(await screen.findByText('Date of birth must be in the past.')).toBeTruthy()

    fill('Date of birth', '1800-01-01')
    fireEvent.click(submitButton())
    expect(await screen.findByText('Date of birth must be within the last 120 years.')).toBeTruthy()
  })

  it('enforces the length limits of the server', async () => {
    await open()
    fillAll({ Address: 'x'.repeat(501) })
    // The inputs cap typing at the limit, but pasted or scripted values must still be rejected.
    fireEvent.click(submitButton())
    expect(await screen.findByText('Address must be 500 characters or fewer.')).toBeTruthy()
  })
})

describe('submit', () => {
  it('AC-02.38 shows the too-many-attempts message when the submit gets 429, and not the server detail', async () => {
    await open({ submit: () => ({ status: 429, body: { title: 'Too Many Requests', detail: 'Rate limit exceeded for this client.' } }) })
    fillAll()

    fireEvent.click(submitButton())

    expect((await screen.findByRole('alert')).textContent).toBe('Too many attempts. Please wait a minute and try again.')
    expect(screen.queryByText(/Rate limit exceeded/)).toBeNull()
  })

  it('sends the trimmed fields without an auth header and shows the confirmation instead of the form', async () => {
    const calls = await open({ submit: () => ({ status: 200, body: submitted }) })
    fillAll({ Phone: '  021 555 0100  ' })

    fireEvent.click(submitButton())

    expect(await screen.findByText('Thank you, your details have been submitted')).toBeTruthy()
    const post = calls.find((call) => call.method === 'POST')!
    expect(post.path).toBe(`/api/public/candidates/${token}/submit`)
    expect(post.body).toEqual({
      dateOfBirth: '1990-04-02',
      phone: '021 555 0100',
      address: '1 Queen Street',
      emergencyContactName: 'Charles Babbage',
      emergencyContactPhone: '021 555 0199',
      emergencyContactRelationship: 'Friend',
    })
    expect(post.headers.get('Authorization')).toBeNull()
    expect(screen.queryByLabelText('Phone')).toBeNull()
    expect(screen.queryByRole('button', { name: 'Upload' })).toBeNull()
  })

  it('shows a pending state while the request runs', async () => {
    let finish: () => void = () => {}
    const gate = new Promise<void>((resolve) => (finish = resolve))
    await open({ submit: () => ({ status: 200, body: submitted }) })
    const original = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if ((input as Request).method === 'POST') await gate
      return original(input, init)
    })
    fillAll()

    fireEvent.click(submitButton())

    expect((await screen.findByRole('button', { name: 'Submitting…' })).hasAttribute('disabled')).toBe(true)
    finish()
    await screen.findByText('Thank you, your details have been submitted')
  })

  it('maps server field errors onto the fields', async () => {
    await open({ submit: () => ({ status: 400, body: { errors: { phone: ['Phone is not a valid number.'], dateOfBirth: ['Too old.'] } } }) })
    fillAll()

    fireEvent.click(submitButton())

    expect(await screen.findByText('Phone is not a valid number.')).toBeTruthy()
    expect(screen.getByText('Too old.')).toBeTruthy()
    expect(screen.getByLabelText('Phone').getAttribute('aria-invalid')).toBe('true')
    expect(screen.queryByText('The action failed. Please try again.')).toBeNull()
  })

  it('shows a generic error when the server fails without field errors, and keeps the form', async () => {
    await open({ submit: () => ({ status: 500 }) })
    fillAll()

    fireEvent.click(submitButton())

    expect(await screen.findByText('The action failed. Please try again.')).toBeTruthy()
    expect(screen.getByLabelText<HTMLInputElement>('Phone').value).toBe('021 555 0100')
  })

  it('shows the server sentence of a 409 on submit', async () => {
    await open({ submit: () => ({ status: 409, body: { errors: { status: ['These details cannot be submitted now.'] } } }) })
    fillAll()

    fireEvent.click(submitButton())

    expect(await screen.findByText('These details cannot be submitted now.')).toBeTruthy()
  })

  it('treats a 403 without a known reason as a generic failure, not as submitted', async () => {
    await open({ submit: () => ({ status: 403, body: { title: 'Forbidden' } }) })
    fillAll()

    fireEvent.click(submitButton())

    expect(await screen.findByText('The action failed. Please try again.')).toBeTruthy()
    expect(screen.getByLabelText('Phone')).toBeTruthy()
  })

  it.each([
    ['expired', 'This link has expired, ask HR for a new one'],
    ['locked', 'Your details have already been submitted'],
  ])('switches to the %s state on a 403', async (reason, title) => {
    await open({ submit: () => ({ status: 403, body: { reason } }) })
    fillAll()

    fireEvent.click(submitButton())

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expect(screen.queryByLabelText('Phone')).toBeNull()
  })
})

describe('documents', () => {
  const pdf = (name = 'cv.pdf', size = 1024) => {
    const file = new File(['%PDF-1.4'], name, { type: 'application/pdf' })
    Object.defineProperty(file, 'size', { value: size })
    return file
  }
  const choose = (file: File) => fireEvent.change(screen.getByLabelText('PDF file'), { target: { files: [file] } })
  const upload = () => fireEvent.click(screen.getByRole('button', { name: 'Upload' }))

  it('offers only the four candidate types and says that a type is replaced', async () => {
    await open()

    const options = within(screen.getByLabelText('Document type')).getAllByRole('option')
    expect(options.map((option) => option.textContent)).toEqual(['Candidate documents', 'ID documents', 'Qualifications', 'Other'])
    expect(screen.getByText(/replaces it/)).toBeTruthy()
    expect(screen.getByText(/optional/)).toBeTruthy()
  })

  it.each([
    [pdf('cv.docx'), 'Only PDF files are accepted.'],
    [pdf('big.pdf', 10 * 1024 * 1024 + 1), 'The file must be 10 MB or smaller.'],
  ])('rejects %s before sending anything', async (file, message) => {
    const calls = await open()
    choose(file)

    upload()

    expect((await screen.findByRole('alert')).textContent).toBe(message)
    expect(calls.filter((call) => call.method === 'POST')).toHaveLength(0)
  })

  it('asks for a file when none is chosen', async () => {
    await open()
    upload()
    expect((await screen.findByRole('alert')).textContent).toBe('Choose a PDF file.')
  })

  it('AC-02.38 shows the too-many-attempts message when an upload gets 429, and not the server detail', async () => {
    await open({ upload: () => ({ status: 429, body: { title: 'Too Many Requests', detail: 'Rate limit exceeded for this client.' } }) })
    choose(pdf('cv.pdf'))

    upload()

    expect((await screen.findByRole('alert')).textContent).toBe('Too many attempts. Please wait a minute and try again.')
    expect(screen.queryByText(/Rate limit exceeded/)).toBeNull()
  })

  it('uploads the chosen type and refreshes the list', async () => {
    let documents: unknown[] = []
    const calls = await open({
      get: () => ({ status: 200, body: { ...portalForm, documents } }),
      upload: () => {
        documents = [passport]
        return { status: 201, body: passport }
      },
    })
    const append = vi.spyOn(FormData.prototype, 'append')
    fireEvent.change(screen.getByLabelText('Document type'), { target: { value: '2' } })
    choose(pdf('passport.pdf'))

    upload()

    expect(await screen.findByRole('row', { name: /passport\.pdf/ })).toBeTruthy()
    expect(screen.getByText('Uploaded passport.pdf.')).toBeTruthy()
    expect(append).toHaveBeenCalledWith('documentTypeId', '2')
    const post = calls.find((call) => call.method === 'POST')!
    expect(post.path).toBe(`/api/public/candidates/${token}/documents`)
    expect(post.headers.get('Authorization')).toBeNull()
    append.mockRestore()
  })

  it('keeps what was typed in the form after an upload', async () => {
    await open({ upload: () => ({ status: 201, body: passport }) })
    fill('Phone', '021 999')
    choose(pdf())

    upload()

    await screen.findByText('Uploaded cv.pdf.')
    await waitFor(() => expect(screen.getByLabelText<HTMLInputElement>('Phone').value).toBe('021 999'))
  })

  it('keeps the typed values when the refresh after an upload fails', async () => {
    let healthy = true
    await open({
      get: () => (healthy ? { status: 200, body: portalForm } : { status: 500 }),
      upload: () => {
        healthy = false
        return { status: 201, body: passport }
      },
    })
    fill('Phone', '021 999')
    choose(pdf())

    upload()

    await screen.findByText('Uploaded cv.pdf.')
    await waitFor(() => expect(vi.mocked(fetch).mock.calls.length).toBeGreaterThan(2))
    expect(screen.getByLabelText<HTMLInputElement>('Phone').value).toBe('021 999')
    expect(screen.queryByText('Something went wrong')).toBeNull()
  })

  it('shows a server error from the upload', async () => {
    await open({ upload: () => ({ status: 400, body: { errors: { file: ['The file is not a valid PDF.'] } } }) })
    choose(pdf())

    upload()

    expect((await screen.findByRole('alert')).textContent).toBe('The file is not a valid PDF.')
  })

  it('switches to the locked state when the upload gets a 403', async () => {
    await open({ upload: () => ({ status: 403, body: { reason: 'locked' } }) })
    choose(pdf())

    upload()

    expect(await screen.findByRole('heading', { name: 'Your details have already been submitted' })).toBeTruthy()
  })
})
