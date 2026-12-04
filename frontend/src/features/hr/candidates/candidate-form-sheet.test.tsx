import { fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { grace, issuedLink, openNewCandidate, serve } from '@/test/candidates'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Sheet = Awaited<ReturnType<typeof openNewCandidate>>

function fill(sheet: Sheet, values: { name?: string; email?: string; position?: string } = {}) {
  fireEvent.change(sheet.getByLabelText('Full name'), { target: { value: values.name ?? ' Grace Hopper ' } })
  fireEvent.change(sheet.getByLabelText('Email'), { target: { value: values.email ?? ' grace@example.com ' } })
  fireEvent.change(sheet.getByLabelText('Position title'), { target: { value: values.position ?? 'Admiral' } })
}

const submit = (sheet: Sheet) => fireEvent.click(sheet.getByRole('button', { name: 'Create candidate' }))

describe('validation', () => {
  it('rejects empty, malformed and over-long values without calling the API', async () => {
    const api = serve([])
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet, { name: '  ', email: 'not-an-email', position: '' })
    submit(sheet)

    expect(await sheet.findByText('Full name is required.')).toBeTruthy()
    expect(sheet.getByText('Enter a valid email address.')).toBeTruthy()
    expect(sheet.getByText('Position title is required.')).toBeTruthy()
    expect(sheet.getByLabelText('Email').getAttribute('aria-invalid')).toBe('true')

    fill(sheet, { name: 'x'.repeat(201), email: '', position: 'y'.repeat(201) })
    submit(sheet)

    expect(await sheet.findByText('Full name must be 200 characters or fewer.')).toBeTruthy()
    expect(sheet.getByText('Email is required.')).toBeTruthy()
    expect(sheet.getByText('Position title must be 200 characters or fewer.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)
  })

  it('maps server validation errors (400) onto the fields', async () => {
    serve([], () => ({
      status: 400,
      body: { status: 400, title: 'Validation failed', errors: { fullName: ['Bad name.'], email: ['Bad email.'] } },
    }))
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet)
    submit(sheet)

    const error = await sheet.findByText('Bad email.')
    expect(error.id).toBe(sheet.getByLabelText('Email').getAttribute('aria-describedby'))
    expect(sheet.getByText('Bad name.')).toBeTruthy()
    expect(sheet.getByLabelText('Position title').getAttribute('aria-invalid')).toBe('false')
    expect(screen.getByRole('dialog', { name: 'New candidate' })).toBeTruthy()
  })

  it('shows a duplicate-email conflict (409) under the email field', async () => {
    serve([], () => ({
      status: 409,
      body: { status: 409, title: 'Conflict', errors: { email: ['A candidate or employee with this email already exists.'] } },
    }))
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet)
    submit(sheet)

    const error = await sheet.findByText('A candidate or employee with this email already exists.')
    expect(error.id).toBe(sheet.getByLabelText('Email').getAttribute('aria-describedby'))
    expect(sheet.queryByText('Could not create the candidate. Please try again.')).toBeNull()
  })

  it('shows a general message for errors that belong to no field', async () => {
    serve([], () => ({ status: 500, body: { status: 500, title: 'Server error' } }))
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet)
    submit(sheet)

    expect(await sheet.findByText('Could not create the candidate. Please try again.')).toBeTruthy()
    expect(sheet.getByRole<HTMLButtonElement>('button', { name: 'Create candidate' }).disabled).toBe(false)
  })
})

describe('create', () => {
  it('posts trimmed values (email off by default), reloads the list and shows the link once', async () => {
    const api = serve([grace], () => ({ status: 201, body: { ...issuedLink, emailSent: false } }))
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet)
    submit(sheet)

    expect(await sheet.findByLabelText('Submission link')).toBeTruthy()
    expect(api.writes()).toEqual([
      {
        method: 'POST',
        path: '/api/admin/candidates',
        query: '',
        body: { fullName: 'Grace Hopper', email: 'grace@example.com', positionTitle: 'Admiral', sendEmail: false },
      },
    ])
    expect(sheet.getByText('No email was sent. Share the link with the candidate yourself.')).toBeTruthy()
    expect(sheet.getByRole('note').textContent).toContain('cannot be shown again')
    await waitFor(() => expect(api.calls.filter((call) => call.method === 'GET')).toHaveLength(2))

    // Closing discards the link: reopening shows an empty form again.
    fireEvent.click(sheet.getByRole('button', { name: 'Done' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    const reopened = await openNewCandidate()
    expect(reopened.getByLabelText<HTMLInputElement>('Full name').value).toBe('')
    expect(reopened.queryByLabelText('Submission link')).toBeNull()
  })

  it('sends sendEmail true when the box is ticked and reports the email as sent', async () => {
    const api = serve([], () => ({ status: 201, body: issuedLink }))
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet)
    fireEvent.click(sheet.getByLabelText('Send the link by email'))
    submit(sheet)

    expect(await sheet.findByText('The link was sent to the candidate by email.')).toBeTruthy()
    expect((api.writes()[0]!.body as { sendEmail: boolean }).sendEmail).toBe(true)
    expect(sheet.getByLabelText<HTMLInputElement>('Submission link').value).toBe(issuedLink.submissionUrl)
  })

  it('disables the form and shows progress while the request runs, and cannot be closed meanwhile', async () => {
    let finish: (() => void) | undefined
    const api = serve([], () => ({ status: 201, body: issuedLink }))
    // Hold the POST open until the test releases it; GETs (including /me) pass through.
    const answer = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if ((input as Request).method !== 'POST') return answer(input, init)
      await new Promise<void>((resolve) => (finish = resolve))
      return answer(input, init)
    })
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet)
    submit(sheet)

    expect((await sheet.findByRole('status')).textContent).toContain('Creating the candidate')
    expect(sheet.getByRole<HTMLButtonElement>('button', { name: 'Creating…' }).disabled).toBe(true)
    expect(sheet.getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(true)
    fireEvent.click(sheet.getByRole('button', { name: 'Close' }))
    expect(screen.getByRole('dialog', { name: 'New candidate' })).toBeTruthy()

    await waitFor(() => expect(finish).toBeDefined())
    finish!()
    expect(await sheet.findByLabelText('Submission link')).toBeTruthy()
    expect(api.writes()).toHaveLength(1)
  })

  it('closes on Cancel without saving', async () => {
    const api = serve([])
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fireEvent.click(sheet.getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()).toHaveLength(0)
  })
})
