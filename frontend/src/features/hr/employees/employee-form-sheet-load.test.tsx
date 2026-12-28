import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { renderApp } from '@/test/render-app'
import { shows } from '@/test/sensitive'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function openSheet() {
  const api = serveEmployeeDetail(employeeDetailOf())
  renderApp(`/app/employees/${detailId}`)
  fireEvent.click(await screen.findByRole('button', { name: 'Edit profile' }))
  const sheet = within(await screen.findByRole('dialog', { name: 'Edit profile' }))
  // AC-41.4: Save is off until the date of birth and address are loaded.
  await waitFor(() => expect(sheet.getByRole<HTMLButtonElement>('button', { name: 'Save changes' }).disabled).toBe(false))
  return { api, sheet }
}

const emergency = (sheet: Awaited<ReturnType<typeof openSheet>>['sheet']) => within(sheet.getByRole('group', { name: 'Emergency contact' }))

describe('edit profile, prefilling', () => {
  it('AC-41.4 prefills every field from the employee and from the personal details it loads on open', async () => {
    const { sheet } = await openSheet()

    expect(shows.calls).toEqual(['PersonalDetails EditProfile'])
    expect(sheet.getByLabelText<HTMLInputElement>('Address (optional)').value).toBe('1 Queen Street, Auckland')

    expect(sheet.getByLabelText<HTMLInputElement>('Full name').value).toBe('Noor Khan')
    expect(sheet.getByLabelText<HTMLInputElement>('Start date (optional)').value).toBe('2026-12-03')
    expect(sheet.getByLabelText<HTMLInputElement>('Date of birth (optional)').value).toBe('1990-04-02')
    expect(emergency(sheet).getByLabelText<HTMLInputElement>('Relationship (optional)').value).toBe('Friend')
  })
})

describe('edit profile, loading the stored personal details (AC-41.4)', () => {
  it('keeps Save off and offers Retry when the details cannot be loaded, so a stored value is never erased', async () => {
    shows.fail = true
    const api = serveEmployeeDetail(employeeDetailOf())
    renderApp(`/app/employees/${detailId}`)
    fireEvent.click(await screen.findByRole('button', { name: 'Edit profile' }))
    const sheet = within(await screen.findByRole('dialog', { name: 'Edit profile' }))

    expect((await sheet.findByRole('alert', {}, { timeout: 3000 })).textContent).toContain('Date of birth and address could not be loaded.')
    expect(sheet.getByRole<HTMLButtonElement>('button', { name: 'Save changes' }).disabled).toBe(true)
    expect(sheet.queryByLabelText('Date of birth (optional)')).toBeNull()

    shows.fail = false
    fireEvent.click(sheet.getByRole('button', { name: 'Retry' }))
    await waitFor(() => expect(sheet.getByRole<HTMLButtonElement>('button', { name: 'Save changes' }).disabled).toBe(false))
    expect(sheet.getByLabelText<HTMLInputElement>('Date of birth (optional)').value).toBe('1990-04-02')
    expect(api.writes()).toHaveLength(0)
  })

  it('shows a loading note and keeps Save off while the details load', async () => {
    const api = serveEmployeeDetail(employeeDetailOf())
    void api
    const original = vi.mocked(fetch).getMockImplementation()!
    let release = () => {}
    const gate = new Promise<void>((resolve) => {
      release = resolve
    })
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if ((input as Request).url.endsWith('/personal-details')) await gate
      return original(input, init)
    })
    renderApp(`/app/employees/${detailId}`)
    fireEvent.click(await screen.findByRole('button', { name: 'Edit profile' }))
    const sheet = within(await screen.findByRole('dialog', { name: 'Edit profile' }))

    expect(sheet.getByRole('status').textContent).toContain('Loading date of birth and address')
    expect(sheet.getByRole<HTMLButtonElement>('button', { name: 'Save changes' }).disabled).toBe(true)
    release()
    await waitFor(() => expect(sheet.getByRole<HTMLButtonElement>('button', { name: 'Save changes' }).disabled).toBe(false))
  })
})
