import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { depot, openNewSite, serve } from '@/test/sites'
import { discard } from '@/test/unsaved'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('create and edit', () => {
  it('creates a site from the header button and reloads the list', async () => {
    const api = serve([depot], () => ({ status: 201, body: { ...depot, id: 'new', name: 'Hamilton Hub' } }))
    renderApp('/app/sites')
    const sheet = await openNewSite()

    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: '  Hamilton Hub ' } })
    fireEvent.change(sheet.getByLabelText('Address'), { target: { value: '5 Victoria St' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Create site' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()).toEqual([
      { method: 'POST', path: '/api/admin/sites', query: '', body: { name: 'Hamilton Hub', address: '5 Victoria St' } },
    ])
    // One list call before the save, one after it.
    expect(api.calls.filter((call) => call.method === 'GET' && call.path === '/api/admin/sites')).toHaveLength(2)
  })

  it('always sends the address as a string, even when left empty', async () => {
    const api = serve([depot], () => ({ status: 201, body: depot }))
    renderApp('/app/sites')
    const sheet = await openNewSite()

    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'Hamilton Hub' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Create site' }))

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toEqual({ name: 'Hamilton Hub', address: '' })
  })

  it('rejects an empty name and over-long values without calling the API', async () => {
    const api = serve([depot])
    renderApp('/app/sites')
    const sheet = await openNewSite()

    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: '   ' } })
    fireEvent.change(sheet.getByLabelText('Address'), { target: { value: 'x'.repeat(501) } })
    fireEvent.click(sheet.getByRole('button', { name: 'Create site' }))

    expect(await sheet.findByText('Name is required.')).toBeTruthy()
    expect(sheet.getByText('Address must be 500 characters or fewer.')).toBeTruthy()
    expect(sheet.getByLabelText('Name').getAttribute('aria-invalid')).toBe('true')

    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'x'.repeat(201) } })
    fireEvent.click(sheet.getByRole('button', { name: 'Create site' }))

    expect(await sheet.findByText('Name must be 200 characters or fewer.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)
  })

  it('shows a duplicate name (409) as an error on the name field and keeps the form open', async () => {
    serve([depot], () => ({
      status: 409,
      body: { status: 409, title: 'Conflict', errors: { name: ['A site with this name already exists.'] } },
    }))
    renderApp('/app/sites')
    const sheet = await openNewSite()

    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'auckland depot' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Create site' }))

    const error = await sheet.findByText('A site with this name already exists.')
    expect(error.id).toBe(sheet.getByLabelText('Name').getAttribute('aria-describedby'))
    expect(sheet.getByLabelText('Address').getAttribute('aria-invalid')).toBe('false')
    expect(screen.getByRole('dialog', { name: 'New site' })).toBeTruthy()
  })

  it('maps server validation errors (400) onto each field', async () => {
    serve([depot], () => ({
      status: 400,
      body: { status: 400, title: 'Validation failed', errors: { name: ['Bad name.'], address: ['Bad address.'] } },
    }))
    renderApp('/app/sites')
    const sheet = await openNewSite()

    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'Hamilton Hub' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Create site' }))

    expect(await sheet.findByText('Bad name.')).toBeTruthy()
    expect(sheet.getByText('Bad address.')).toBeTruthy()
  })

  it('shows a general message for errors that belong to no field', async () => {
    serve([depot], () => ({ status: 500, body: { status: 500, title: 'Server error' } }))
    renderApp('/app/sites')
    const sheet = await openNewSite()

    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'Hamilton Hub' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Create site' }))

    expect(await sheet.findByText('Could not save the site. Please try again.')).toBeTruthy()
    expect(sheet.getByLabelText('Name').getAttribute('aria-invalid')).toBe('false')
  })

  it('edits a site in a form pre-filled with its current values', async () => {
    const api = serve([depot], () => ({ status: 200, body: { ...depot, name: 'Auckland North' } }))
    renderApp('/app/sites')
    fireEvent.click(await screen.findByRole('button', { name: 'Edit Auckland Depot' }))
    const sheet = within(await screen.findByRole('dialog', { name: 'Edit site' }))

    expect(sheet.getByLabelText<HTMLInputElement>('Name').value).toBe('Auckland Depot')
    expect(sheet.getByLabelText<HTMLTextAreaElement>('Address').value).toBe('1 Queen Street, Auckland')
    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'Auckland North' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Save changes' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()).toEqual([
      {
        method: 'PUT',
        path: `/api/admin/sites/${depot.id}`,
        query: '',
        body: { name: 'Auckland North', address: '1 Queen Street, Auckland' },
      },
    ])
  })

  it('closes with the Close button of the sheet', async () => {
    serve([depot])
    renderApp('/app/sites')
    const sheet = await openNewSite()

    fireEvent.click(sheet.getByRole('button', { name: 'Close' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  it('AC-48.14 closes on Cancel without saving once the typed name is discarded, and reopens empty', async () => {
    const api = serve([depot])
    renderApp('/app/sites')
    const sheet = await openNewSite()
    fireEvent.change(sheet.getByLabelText('Name'), { target: { value: 'Abandoned' } })

    fireEvent.click(sheet.getByRole('button', { name: 'Cancel' }))
    await discard()
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())

    const reopened = await openNewSite()
    expect(reopened.getByLabelText<HTMLInputElement>('Name').value).toBe('')
    expect(api.writes()).toHaveLength(0)
  })
})
