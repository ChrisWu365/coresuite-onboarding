import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const reason = 'Changing the email address needs access to pay rates and personal details, because contracts are sent there.'

async function open(employee = employeeDetailOf()) {
  const api = serveEmployeeDetail(employee, () => ({ status: 200, body: {} }))
  renderApp(`/app/employees/${detailId}`)
  fireEvent.click(await screen.findByRole('button', { name: 'Edit profile' }))
  const sheet = within(await screen.findByRole('dialog', { name: 'Edit profile' }))
  await waitFor(() => expect(sheet.getByRole<HTMLButtonElement>('button', { name: 'Save changes' }).disabled).toBe(false))
  return { api, sheet }
}

describe('the email address of an employee', () => {
  it.each(['pay.read', 'sensitive_data.read'] as const)('AC-35.18 is read only without %s, with the reason, and is sent unchanged', async (missing) => {
    signInAs('Admin', permissionsOf.Admin.filter((permission) => permission !== missing))
    const { api, sheet } = await open()

    const email = sheet.getByLabelText<HTMLInputElement>('Email')
    expect(email.readOnly).toBe(true)
    expect(sheet.getByText(reason).id).toBe(email.getAttribute('aria-describedby'))
    fireEvent.change(sheet.getByLabelText('Full name'), { target: { value: 'Noor K' } })
    fireEvent.click(sheet.getByRole('button', { name: 'Save changes' }))

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ fullName: 'Noor K', email: 'noor@example.com' })
  })

  it('AC-35.18 does not hold a read only address against the save, whatever its format', async () => {
    signInAs('Admin', permissionsOf.Admin.filter((permission) => permission !== 'pay.read'))
    const { api, sheet } = await open({ ...employeeDetailOf(), email: 'noor@intranet' })

    fireEvent.click(sheet.getByRole('button', { name: 'Save changes' }))

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ email: 'noor@intranet' })
  })

  it('AC-35.18 can be changed with both, and no reason is shown', async () => {
    const { sheet } = await open()

    expect(sheet.getByLabelText<HTMLInputElement>('Email').readOnly).toBe(false)
    expect(sheet.queryByText(reason)).toBeNull()
  })
})
