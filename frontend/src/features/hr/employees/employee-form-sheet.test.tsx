import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function openSheet(over: Parameters<typeof employeeDetailOf>[0] = {}, write?: Parameters<typeof serveEmployeeDetail>[1]) {
  const api = serveEmployeeDetail(employeeDetailOf(over), write)
  renderApp(`/employees/${detailId}`)
  fireEvent.click(await screen.findByRole('button', { name: 'Edit profile' }))
  const sheet = within(await screen.findByRole('dialog', { name: 'Edit profile' }))
  return { api, sheet }
}

type Sheet = Awaited<ReturnType<typeof openSheet>>['sheet']
const fill = (sheet: Sheet, label: string, value: string) =>
  fireEvent.change(sheet.getByLabelText(label), { target: { value } })
// "Phone (optional)" is in two sections (personal and emergency contact): pick the section.
const personal = (sheet: Sheet) => within(sheet.getByRole('group', { name: 'Personal details' }))
const emergency = (sheet: Sheet) => within(sheet.getByRole('group', { name: 'Emergency contact' }))
const save = (sheet: Sheet) => fireEvent.click(sheet.getByRole('button', { name: 'Save changes' }))

describe('edit profile', () => {
  it('rejects a start date that does not exist', async () => {
    const { api, sheet } = await openSheet()

    // jsdom blanks an impossible value in a date input (as browsers do), so the field is made a text input to reach the schema.
    sheet.getByLabelText<HTMLInputElement>('Start date (optional)').type = 'text'
    fill(sheet, 'Start date (optional)', '2026-02-30')
    save(sheet)

    expect(await sheet.findByText('Enter a valid date.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)
  })

  it('prefills every field from the employee', async () => {
    const { sheet } = await openSheet()

    expect(sheet.getByLabelText<HTMLInputElement>('Full name').value).toBe('Noor Khan')
    expect(sheet.getByLabelText<HTMLInputElement>('Start date (optional)').value).toBe('2026-12-03')
    expect(sheet.getByLabelText<HTMLInputElement>('Date of birth (optional)').value).toBe('1990-04-02')
    expect(emergency(sheet).getByLabelText<HTMLInputElement>('Relationship (optional)').value).toBe('Friend')
  })

  it('validates required fields, formats and lengths without calling the API', async () => {
    const { api, sheet } = await openSheet()

    fill(sheet, 'Full name', ' ')
    fill(sheet, 'Email', 'not-an-email')
    fill(sheet, 'Position title', '')
    fill(sheet, 'Date of birth (optional)', '2999-01-01')
    fireEvent.change(personal(sheet).getByLabelText('Phone (optional)'), { target: { value: 'x'.repeat(51) } })
    save(sheet)

    expect(await sheet.findByText('Full name is required.')).toBeTruthy()
    expect(sheet.getByText('Enter a valid email address.')).toBeTruthy()
    expect(sheet.getByText('Position title is required.')).toBeTruthy()
    expect(sheet.getByText('Date of birth must be in the past.')).toBeTruthy()
    expect(sheet.getByText('Phone must be 50 characters or fewer.')).toBeTruthy()

    fill(sheet, 'Date of birth (optional)', '1800-01-01')
    save(sheet)
    expect(await sheet.findByText('Date of birth must be within the last 120 years.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)
  })

  it('sends the whole profile, clears emptied optional fields, and refreshes the detail', async () => {
    const { api, sheet } = await openSheet({}, ({ body }) => {
      api.set(employeeDetailOf({ fullName: 'Noor K', phone: null }))
      return { status: 200, body: { ...(body as object) } }
    })

    fill(sheet, 'Full name', '  Noor K ')
    fireEvent.change(personal(sheet).getByLabelText('Phone (optional)'), { target: { value: '' } })
    save(sheet)

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(await screen.findByRole('heading', { name: 'Noor K' })).toBeTruthy()
    expect(api.writes()[0]).toMatchObject({ method: 'PUT', path: `/api/admin/employees/${detailId}` })
    expect(api.writes()[0]!.body).toEqual({
      fullName: 'Noor K',
      email: 'noor@example.com',
      positionTitle: 'Chef',
      startDate: '2026-12-03',
      dateOfBirth: '1990-04-02',
      phone: null,
      address: '1 Queen Street, Auckland',
      emergencyContactName: 'Charles Babbage',
      emergencyContactPhone: '021 555 0199',
      emergencyContactRelationship: 'Friend',
      keepPersonalDetails: false,
    })
  })

  it('maps server field errors onto the fields and keeps the sheet open', async () => {
    const { sheet } = await openSheet({}, () => ({
      status: 400,
      body: { title: 'Bad', errors: { email: ['Email is not valid.'], dateOfBirth: ['Date of birth must be in the past.'] } },
    }))

    save(sheet)

    expect(await sheet.findByText('Email is not valid.')).toBeTruthy()
    expect(sheet.getByText('Date of birth must be in the past.')).toBeTruthy()
    expect(screen.getByRole('dialog')).toBeTruthy()
  })

  it('shows a general message for an error without a field, and Cancel closes the sheet', async () => {
    const { sheet } = await openSheet({}, () => ({ status: 500, body: { title: 'Boom' } }))

    save(sheet)
    expect((await sheet.findByText('The action failed. Please try again.')).getAttribute('role')).toBe('alert')

    fireEvent.click(sheet.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  it('shows the pending state while saving', async () => {
    let release: () => void = () => undefined
    const { sheet } = await openSheet({}, () => ({ status: 200 }))
    const original = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if ((input as Request).method === 'PUT') await new Promise<void>((resolve) => (release = resolve))
      return original(input, init)
    })

    save(sheet)

    const pending = await sheet.findByRole('button', { name: 'Saving…' })
    expect((pending as HTMLButtonElement).disabled).toBe(true)
    release()
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })
})

describe('edit profile while saving', () => {
  it('ignores Escape and the overlay until the request has finished', async () => {
    let release: () => void = () => undefined
    const { sheet } = await openSheet({}, () => ({ status: 200 }))
    const original = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if ((input as Request).method === 'PUT') await new Promise<void>((resolve) => (release = resolve))
      return original(input, init)
    })

    save(sheet)
    await sheet.findByRole('button', { name: 'Saving…' })
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    const overlay = document.querySelector('[data-slot="sheet-overlay"]')
    if (overlay) fireEvent.pointerDown(overlay)

    expect(screen.getByRole('dialog')).toBeTruthy()
    release()
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })
})

// AC-31.19: the form decides once, when it opens, whether the two personal fields are offered, and tells the server.
describe('edit profile, personal details decision', () => {
  const withheldPersonal = { dateOfBirth: null, address: null, withheld: ['Personal' as const] }
  // Waits until the page shows the refetched record: its note about the withheld details goes away. A request alone would not prove that.
  const refetchDetail = async () => {
    const notes = () => screen.queryAllByText('You do not have access to these details').length
    const before = notes()
    expect(before).toBeGreaterThan(0)
    window.dispatchEvent(new Event('visibilitychange'))
    await waitFor(() => expect(notes()).toBeLessThan(before))
  }

  it('sends keepPersonalDetails true with null for both when the fields were not offered', async () => {
    const { api, sheet } = await openSheet({ ...withheldPersonal })

    expect(sheet.queryByLabelText('Date of birth (optional)')).toBeNull()
    save(sheet)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ keepPersonalDetails: true, dateOfBirth: null, address: null })
  })

  it('keeps the decision when a refetch while the form is open turns the withheld list empty', async () => {
    const { api, sheet } = await openSheet({ ...withheldPersonal })

    api.set(employeeDetailOf({ dateOfBirth: null, address: null, withheld: [] }))
    await refetchDetail()

    expect(sheet.queryByLabelText('Date of birth (optional)')).toBeNull()
    expect(sheet.queryByLabelText('Address (optional)')).toBeNull()
    save(sheet)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ keepPersonalDetails: true, dateOfBirth: null, address: null })
  })

  it('sends keepPersonalDetails false with the values when the fields were offered', async () => {
    const { api, sheet } = await openSheet()

    save(sheet)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ keepPersonalDetails: false, dateOfBirth: '1990-04-02', address: '1 Queen Street, Auckland' })
  })

  it('takes a new decision each time the form opens', async () => {
    const { api, sheet } = await openSheet({ ...withheldPersonal })
    fireEvent.click(sheet.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())

    api.set(employeeDetailOf())
    await refetchDetail()
    fireEvent.click(await screen.findByRole('button', { name: 'Edit profile' }))
    const reopened = within(await screen.findByRole('dialog', { name: 'Edit profile' }))

    expect(reopened.getByLabelText<HTMLInputElement>('Date of birth (optional)').value).toBe('1990-04-02')
    save(reopened)
    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ keepPersonalDetails: false, dateOfBirth: '1990-04-02' })
  })
})
