import { fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { dialogClosed, fieldProblem, openDialog, servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const openSheet = () => openDialog('New company', 'New company')
const fill = (name: string) => fireEvent.change(screen.getByLabelText('Name'), { target: { value: name } })

describe('new company sheet', () => {
  it('AC-34.5 offers Trial and Active, starts on Trial, and explains the last day in New Zealand time', async () => {
    servePlatform()
    renderApp('/platform')
    const sheet = await openSheet()

    expect(sheet.getByLabelText<HTMLSelectElement>('Status').value).toBe('Trial')
    expect(sheet.getAllByRole('option').map((option) => option.textContent)).toEqual(['Trial', 'Active'])
    expect(sheet.getByLabelText('Last day with access (optional)')).toBeTruthy()
    expect(sheet.getByText('New Zealand time. Leave empty for no end date.')).toBeTruthy()
  })

  it('AC-34.5 creates the company and lands on its page with the success alert and the owner invitation', async () => {
    const api = servePlatform()
    const router = renderApp('/platform')
    const sheet = await openSheet()

    fill('  Totara Staffing ')
    fireEvent.change(sheet.getByLabelText('Status'), { target: { value: 'Active' } })
    fireEvent.change(sheet.getByLabelText('Last day with access (optional)'), { target: { value: '2027-03-31' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Create company' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/platform/t-new'))
    expect(await screen.findByRole('heading', { name: 'Totara Staffing', level: 1 })).toBeTruthy()
    expect(screen.getByText('Company created')).toBeTruthy()
    expect(screen.getByText('Invite its owner to get started.')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Send invitation' })).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'POST', path: '/api/platform/tenants', body: { name: 'Totara Staffing', status: 'Active', expiresOn: '2027-03-31' } }])
  })

  it('AC-34.5 sends no last day when the field is empty', async () => {
    const api = servePlatform()
    renderApp('/platform')
    const sheet = await openSheet()

    fill('Totara Staffing')
    fireEvent.click(sheet.getByRole('button', { name: 'Create company' }))

    await screen.findByText('Company created')
    expect(api.writes()[0]?.body).toEqual({ name: 'Totara Staffing', status: 'Trial', expiresOn: null })
  })

  it('AC-34.6 asks for a name before sending anything', async () => {
    const api = servePlatform()
    renderApp('/platform')
    const sheet = await openSheet()

    fill('   ')
    fireEvent.click(sheet.getByRole('button', { name: 'Create company' }))

    expect(await sheet.findByText('Enter the company name.')).toBeTruthy()
    expect(api.writes()).toEqual([])
  })

  it('AC-34.6 shows a name in use under the name field and keeps the sheet open', async () => {
    servePlatform({ writes: { 'POST /api/platform/tenants': fieldProblem({ name: ['A company with this name already exists'] }) } })
    renderApp('/platform')
    const sheet = await openSheet()

    fill('harbour crew')
    fireEvent.click(sheet.getByRole('button', { name: 'Create company' }))

    expect(await sheet.findByText('A company with this name already exists')).toBeTruthy()
    expect(sheet.getByLabelText('Name').getAttribute('aria-invalid')).toBe('true')
    expect(screen.getByRole('dialog', { name: 'New company' })).toBeTruthy()
  })

  it('AC-34.6 shows a last day before today under the date field', async () => {
    servePlatform({ writes: { 'POST /api/platform/tenants': fieldProblem({ expiresOn: ['The last day cannot be before today'] }) } })
    renderApp('/platform')
    const sheet = await openSheet()

    fill('Totara Staffing')
    fireEvent.change(sheet.getByLabelText('Last day with access (optional)'), { target: { value: '2026-12-01' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Create company' }))

    expect(await sheet.findByText('The last day cannot be before today')).toBeTruthy()
    expect(sheet.getByLabelText('Last day with access (optional)').getAttribute('aria-invalid')).toBe('true')
  })

  it('shows any other refusal as the alert at the top', async () => {
    servePlatform({ writes: { 'POST /api/platform/tenants': { status: 409, body: { title: 'Conflict', status: 409, errors: { status: ['Something else happened.'] } } } } })
    renderApp('/platform')
    const sheet = await openSheet()

    fill('Totara Staffing')
    fireEvent.click(sheet.getByRole('button', { name: 'Create company' }))

    expect(await sheet.findByText('Something else happened.')).toBeTruthy()
  })

  it('cannot be closed while saving, and says it is creating', async () => {
    servePlatform()
    const answer = vi.mocked(fetch).getMockImplementation()!
    let release = () => {}
    const held = new Promise<void>((resolve) => (release = resolve))
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if ((input as Request).method === 'POST') await held
      return answer(input, init)
    })
    renderApp('/platform')
    const sheet = await openSheet()

    fill('Totara Staffing')
    fireEvent.click(sheet.getByRole('button', { name: 'Create company' }))

    expect(await sheet.findByText('Creating the company…')).toBeTruthy()
    expect(sheet.getByRole('button', { name: 'Creating…' }).hasAttribute('disabled')).toBe(true)
    expect(sheet.getByRole('button', { name: 'Cancel' }).hasAttribute('disabled')).toBe(true)
    expect(sheet.queryByRole('button', { name: 'Close' })).toBeNull()
    fireEvent.keyDown(sheet.getByLabelText('Name'), { key: 'Escape' })
    expect(screen.getByRole('dialog', { name: 'New company' })).toBeTruthy()
    release()
    await screen.findByText('Company created')
  })

  it('Cancel closes the sheet without creating anything', async () => {
    const api = servePlatform()
    renderApp('/platform')
    const sheet = await openSheet()

    fill('Totara Staffing')
    fireEvent.click(sheet.getByRole('button', { name: 'Cancel' }))

    await dialogClosed()
    expect(api.writes()).toEqual([])
  })
})
