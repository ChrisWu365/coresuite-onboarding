import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { dialogClosed, fieldProblem, harbour, kauri, openDialog, refusal, servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const stale = refusal(409, 'tenant_stale', { status: ['This company was changed by someone else. Reload and try again.'] })

describe('rename', () => {
  it('AC-34.27 starts from the current name and sends the new one with the loaded version', async () => {
    const api = servePlatform({ companies: [{ ...harbour, version: 7 }] })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    const dialog = await openDialog('Rename', 'Rename company')

    expect(dialog.getByLabelText<HTMLInputElement>('Name').value).toBe('Harbour Crew')
    fireEvent.change(dialog.getByLabelText('Name'), { target: { value: ' Harbour Crew Ltd ' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    await dialogClosed()
    expect(await screen.findByRole('heading', { name: 'Harbour Crew Ltd', level: 1 })).toBeTruthy()
    expect(screen.getByText('Company renamed')).toBeTruthy()
    expect(screen.getByText('Its members see the new name from their next page.')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'PUT', path: '/api/platform/tenants/t-harbour/name', body: { name: 'Harbour Crew Ltd', version: 7 } }])
  })

  it('AC-34.27 refuses an empty name before sending anything', async () => {
    const api = servePlatform()
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    const dialog = await openDialog('Rename', 'Rename company')

    fireEvent.change(dialog.getByLabelText('Name'), { target: { value: '  ' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    expect(await dialog.findByText('Enter the company name.')).toBeTruthy()
    expect(api.writes()).toEqual([])
  })

  it('AC-34.27 shows a name another company uses under the field and keeps the dialog open', async () => {
    servePlatform({ writes: { 'PUT /api/platform/tenants/t-harbour/name': fieldProblem({ name: ['A company with this name already exists'] }) } })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    const dialog = await openDialog('Rename', 'Rename company')

    fireEvent.change(dialog.getByLabelText('Name'), { target: { value: 'kauri crew' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    expect(await dialog.findByText('A company with this name already exists')).toBeTruthy()
    expect(dialog.getByLabelText('Name').getAttribute('aria-invalid')).toBe('true')
    expect(screen.getByRole('dialog', { name: 'Rename company' })).toBeTruthy()
  })

  it('AC-34.13 closes the dialog and offers Reload when someone else changed the company; Reload reads it again', async () => {
    const api = servePlatform({ writes: { 'PUT /api/platform/tenants/t-harbour/name': stale } })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    const dialog = await openDialog('Rename', 'Rename company')

    fireEvent.change(dialog.getByLabelText('Name'), { target: { value: 'Harbour Crew Ltd' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    await dialogClosed()
    expect(await screen.findByText('This company was changed by someone else')).toBeTruthy()
    expect(screen.getByText('Reload to see the current details.')).toBeTruthy()
    api.store.set('t-harbour', { ...harbour, name: 'Harbour Crew (2)', version: 2 })
    fireEvent.click(screen.getByRole('button', { name: 'Reload' }))

    expect(await screen.findByRole('heading', { name: 'Harbour Crew (2)', level: 1 })).toBeTruthy()
    expect(screen.queryByText('This company was changed by someone else')).toBeNull()
  })

  it('AC-34.13 sends the new version with the next change, not the old one', async () => {
    const api = servePlatform({ companies: [{ ...harbour, version: 3 }] })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    for (const name of ['One', 'Two']) {
      const dialog = await openDialog('Rename', 'Rename company')
      fireEvent.change(dialog.getByLabelText('Name'), { target: { value: name } })
      fireEvent.click(dialog.getByRole('button', { name: 'Save' }))
      await screen.findByRole('heading', { name, level: 1 })
      await dialogClosed()
    }

    expect(api.writes().map((call) => (call.body as { version: number }).version)).toEqual([3, 4])
  })
})

describe('change last day', () => {
  it('AC-34.12 starts from the current last day, sends the new one, and says it applies at once', async () => {
    const api = servePlatform({ companies: [{ ...kauri, version: 2 }] })
    renderApp('/platform/t-kauri')
    await screen.findByRole('heading', { name: 'Kauri Crew', level: 1 })
    const dialog = await openDialog('Change last day', 'Change last day')

    expect(dialog.getByLabelText<HTMLInputElement>('Last day with access').value).toBe('2027-03-15')
    expect(dialog.getByText('New Zealand time. Access ends at the end of this day.')).toBeTruthy()
    fireEvent.change(dialog.getByLabelText('Last day with access'), { target: { value: '2027-06-30' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    await dialogClosed()
    expect(await screen.findByText('Last day changed')).toBeTruthy()
    expect(screen.getByText('It applies at once.')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'PUT', path: '/api/platform/tenants/t-kauri/expiry', body: { expiresOn: '2027-06-30', version: 2 } }])
    expect(within(screen.getByRole('heading', { name: 'Summary' }).closest('section')!).getByText('30 Jun 2027')).toBeTruthy()
  })

  it('AC-34.12 clears the last day with "No end date"', async () => {
    const api = servePlatform()
    renderApp('/platform/t-kauri')
    await screen.findByRole('heading', { name: 'Kauri Crew', level: 1 })
    const dialog = await openDialog('Change last day', 'Change last day')

    fireEvent.click(dialog.getByRole('checkbox', { name: 'No end date' }))
    expect(dialog.getByLabelText('Last day with access').hasAttribute('disabled')).toBe(true)
    expect(dialog.getByText('No end date: access does not end.')).toBeTruthy()
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    await dialogClosed()
    expect(api.writes()[0]?.body).toEqual({ expiresOn: null, version: 1 })
    expect(within(screen.getByRole('heading', { name: 'Summary' }).closest('section')!).getByText('No end date')).toBeTruthy()
  })

  it('AC-34.12 opens with "No end date" ticked for a company without a last day, and asks for a day once it is unticked', async () => {
    const api = servePlatform({ companies: [harbour] })
    renderApp('/platform/t-harbour')
    await screen.findByRole('heading', { name: 'Harbour Crew', level: 1 })
    const dialog = await openDialog('Change last day', 'Change last day')

    const none = dialog.getByRole<HTMLInputElement>('checkbox', { name: 'No end date' })
    expect(none.checked).toBe(true)
    fireEvent.click(none)
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    expect(await dialog.findByText('Enter the last day, or choose No end date.')).toBeTruthy()
    expect(api.writes()).toEqual([])
  })

  it('AC-34.12 shows a day before today (refused by the server, which knows the New Zealand date) under the field', async () => {
    servePlatform({ writes: { 'PUT /api/platform/tenants/t-kauri/expiry': fieldProblem({ expiresOn: ['The last day cannot be before today'] }) } })
    renderApp('/platform/t-kauri')
    await screen.findByRole('heading', { name: 'Kauri Crew', level: 1 })
    const dialog = await openDialog('Change last day', 'Change last day')

    fireEvent.change(dialog.getByLabelText('Last day with access'), { target: { value: '2026-12-01' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    expect(await dialog.findByText('The last day cannot be before today')).toBeTruthy()
    expect(screen.getByRole('dialog', { name: 'Change last day' })).toBeTruthy()
  })

  it('AC-34.13 offers Reload when the company changed meanwhile', async () => {
    servePlatform({ writes: { 'PUT /api/platform/tenants/t-kauri/expiry': stale } })
    renderApp('/platform/t-kauri')
    await screen.findByRole('heading', { name: 'Kauri Crew', level: 1 })
    const dialog = await openDialog('Change last day', 'Change last day')

    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(screen.getByText('This company was changed by someone else')).toBeTruthy())
    expect(screen.queryByRole('dialog')).toBeNull()
  })
})
