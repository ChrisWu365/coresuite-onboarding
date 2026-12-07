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

function fill(sheet: Sheet, values: { name?: string; email?: string; position?: string; pay?: string; mobile?: string } = {}) {
  fireEvent.change(sheet.getByLabelText('Preferred name'), { target: { value: values.name ?? ' Grace Hopper ' } })
  fireEvent.change(sheet.getByLabelText('Email'), { target: { value: values.email ?? ' grace@example.com ' } })
  fireEvent.change(sheet.getByLabelText('Job role'), { target: { value: values.position ?? 'Admiral' } })
  fireEvent.change(sheet.getByLabelText('Pay rate (NZD per hour)'), { target: { value: values.pay ?? '31.25' } })
  fireEvent.change(sheet.getByLabelText('Mobile phone (optional)'), { target: { value: values.mobile ?? '' } })
}

const submit = (sheet: Sheet) => fireEvent.click(sheet.getByRole('button', { name: 'Create candidate' }))

describe('validation', () => {
  it('AC-10.2 rejects empty, malformed and over-long values without calling the API', async () => {
    const api = serve([])
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet, { name: '  ', email: 'not-an-email', position: '', pay: '' })
    submit(sheet)

    expect(await sheet.findByText('Preferred name is required.')).toBeTruthy()
    expect(sheet.getByText('Enter a valid email address.')).toBeTruthy()
    expect(sheet.getByText('Pay rate is required.')).toBeTruthy()
    expect(sheet.getByText('Job role is required.')).toBeTruthy()
    expect(sheet.getByLabelText('Email').getAttribute('aria-invalid')).toBe('true')

    fill(sheet, { name: 'x'.repeat(101), email: '', position: 'y'.repeat(201), mobile: '1'.repeat(51), pay: '1' })
    submit(sheet)

    expect(await sheet.findByText('Preferred name must be 100 characters or fewer.')).toBeTruthy()
    expect(sheet.getByText('Email is required.')).toBeTruthy()
    expect(sheet.getByText('Job role must be 200 characters or fewer.')).toBeTruthy()
    expect(sheet.getByText('Mobile phone must be 50 characters or fewer.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)
  })

  it.each([
    ['0', 'Pay rate must be greater than 0.'],
    ['-5', 'Enter the pay rate as a number with at most 2 decimals.'],
    ['12.345', 'Enter the pay rate as a number with at most 2 decimals.'],
    ['abc', 'Enter the pay rate as a number with at most 2 decimals.'],
    ['1000.01', 'Pay rate must be 1000 or less.'],
  ])('AC-10.2 rejects the pay rate %s without calling the API', async (pay, message) => {
    const api = serve([])
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet, { pay })
    submit(sheet)

    expect(await sheet.findByText(message)).toBeTruthy()
    expect(api.writes()).toHaveLength(0)
  })

  it('AC-10.2 maps server validation errors (400) onto the fields', async () => {
    serve([], () => ({
      status: 400,
      body: { status: 400, title: 'Validation failed', errors: { fullName: ['Bad name.'], email: ['Bad email.'], payRate: ['Bad rate.'], mobilePhone: ['Bad phone.'] } },
    }))
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet)
    submit(sheet)

    const error = await sheet.findByText('Bad email.')
    expect(error.id).toBe(sheet.getByLabelText('Email').getAttribute('aria-describedby'))
    expect(sheet.getByText('Bad name.')).toBeTruthy()
    expect(sheet.getByText('Bad rate.')).toBeTruthy()
    expect(sheet.getByText('Bad phone.')).toBeTruthy()
    expect(sheet.getByLabelText('Job role').getAttribute('aria-invalid')).toBe('false')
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
  it('AC-10.1 posts trimmed values with the pay rate as a number and no mobile phone when blank (email off by default), reloads the list and shows the link once', async () => {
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
        body: { fullName: 'Grace Hopper', email: 'grace@example.com', positionTitle: 'Admiral', payRate: 31.25, sendEmail: false },
      },
    ])
    expect(sheet.getByText('No email was sent. Share the link with the candidate yourself.')).toBeTruthy()
    expect(sheet.getByRole('note').textContent).toContain('cannot be shown again')
    await waitFor(() => expect(api.calls.filter((call) => call.method === 'GET')).toHaveLength(2))

    // Closing discards the link: reopening shows an empty form again.
    fireEvent.click(sheet.getByRole('button', { name: 'Done' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    const reopened = await openNewCandidate()
    expect(reopened.getByLabelText<HTMLInputElement>('Preferred name').value).toBe('')
    expect(reopened.queryByLabelText('Submission link')).toBeNull()
  })

  it('AC-10.1 sends the mobile phone when given', async () => {
    const api = serve([], () => ({ status: 201, body: issuedLink }))
    renderApp('/candidates')
    const sheet = await openNewCandidate()

    fill(sheet, { mobile: '+64 21 555 0100', pay: '1000' })
    submit(sheet)

    expect(await sheet.findByLabelText('Submission link')).toBeTruthy()
    expect(api.writes()[0]!.body).toMatchObject({ mobilePhone: '+64 21 555 0100', payRate: 1000 })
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
