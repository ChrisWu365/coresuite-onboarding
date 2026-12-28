import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { PermissionKey } from '@/api/me-api'
import { getAccessToken } from '@/auth/userManager'
import { fill, submit } from '@/test/candidate-form'
import { grace, issuedLink, openNewCandidate, serve, serveDetail, detailId as candidateId, detailOf } from '@/test/candidates'
import { detailId as employeeId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const without = (...lacking: PermissionKey[]) => permissionsOf.Admin.filter((permission) => !lacking.includes(permission))
const noAccess = 'You do not have access to these details'

describe('AC-31.20 AC-31.23 new candidate without full access', () => {
  it('with full access the pay rate is required and the email choice is offered, as before', async () => {
    signInAs('Admin')
    const api = serve([])
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()

    expect(sheet.getByLabelText('Send the link by email')).toBeTruthy()
    fill(sheet, { pay: '' })
    submit(sheet)
    expect(await sheet.findByText('Pay rate is required.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)
  })

  it('AC-31.20 without pay.read there is no pay rate field and null is sent', async () => {
    signInAs('Admin', without('pay.read'))
    const api = serve([], () => ({ status: 201, body: issuedLink }))
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()

    expect(sheet.queryByLabelText('Pay rate (NZD per hour)')).toBeNull()
    fireEvent.change(sheet.getByLabelText('Preferred name'), { target: { value: 'Grace Hopper' } })
    fireEvent.change(sheet.getByLabelText('Email'), { target: { value: 'grace@example.com' } })
    fireEvent.change(sheet.getByLabelText('Job role'), { target: { value: 'Admiral' } })
    fireEvent.change(sheet.getByLabelText('Start date'), { target: { value: '2026-12-14' } })
    submit(sheet)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ payRate: null })
  })

  it.each(['sensitive_data.read', 'health.read', 'pay.read'] as const)('AC-31.23 without %s the email choice is not offered and the server is asked to email', async (lacking) => {
    signInAs('Admin', without(lacking))
    const api = serve([], () => ({ status: 201, body: { ...issuedLink, submissionUrl: null } }))
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()

    expect(sheet.queryByLabelText('Send the link by email')).toBeNull()
    if (lacking === 'pay.read') {
      for (const [label, value] of [['Preferred name', 'Grace Hopper'], ['Email', 'grace@example.com'], ['Job role', 'Admiral'], ['Start date', '2026-12-14']]) {
        fireEvent.change(sheet.getByLabelText(label!), { target: { value } })
      }
    } else {
      fill(sheet)
    }
    submit(sheet)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ sendEmail: true })
  })

  it('AC-31.23 a null link with the email sent says so and shows no link', async () => {
    signInAs('Admin', without('health.read'))
    serve([], () => ({ status: 201, body: { ...issuedLink, submissionUrl: null, email: 'Sent' } }))
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()

    fill(sheet, { pay: '31.25' })
    submit(sheet)

    expect(await sheet.findByText('Email sent')).toBeTruthy()
    expect(sheet.getByText(/The link is not shown here/)).toBeTruthy()
    expect(sheet.queryByLabelText('Submission link')).toBeNull()
    expect(sheet.queryByRole('button', { name: 'Copy link' })).toBeNull()
  })

  it('AC-31.23 a null link with the email failed says a colleague with full access must make a new link', async () => {
    signInAs('Admin', without('health.read'))
    serve([grace], () => ({ status: 201, body: { ...issuedLink, submissionUrl: null, email: 'Failed' } }))
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()

    fill(sheet, { pay: '31.25' })
    submit(sheet)

    expect(await sheet.findByText('The email could not be sent')).toBeTruthy()
    expect(sheet.getByText(/Ask a colleague with full access to make a new link\./)).toBeTruthy()
    expect(sheet.queryByText(/old link/)).toBeNull() // a new candidate has no old link
  })
})

describe('AC-31.23 a new link without full access', () => {
  async function regenerate(permissions: readonly PermissionKey[], reply: { submissionUrl: string | null; email: 'Sent' | 'NotRequested' | 'Failed' }) {
    signInAs('Admin', permissions)
    const api = serveDetail(detailOf({ status: 'Invited' }), () => ({ status: 200, body: { ...issuedLink, ...reply } }))
    renderApp(`/app/candidates/${candidateId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })
    fireEvent.click(screen.getByRole('button', { name: 'Regenerate link' }))
    return { api, dialog: within(await screen.findByRole('dialog', { name: 'Regenerate link' })) }
  }

  it('with full access the email choice stays and the link is shown', async () => {
    const { api, dialog } = await regenerate(permissionsOf.Admin, { submissionUrl: 'https://example.test/onboard/new', email: 'NotRequested' })

    fireEvent.click(dialog.getByLabelText('Send the link by email')) // ticked by default (AC-46.25)
    fireEvent.click(dialog.getByRole('button', { name: 'Regenerate link' }))

    expect(await screen.findByLabelText<HTMLInputElement>('Submission link')).toBeTruthy()
    expect(api.writes()[0]!.body).toEqual({ sendEmail: false })
  })

  it('without full access there is no email choice, the server is asked to email and "Email sent" is shown', async () => {
    const { api, dialog } = await regenerate(without('pay.read'), { submissionUrl: null, email: 'Sent' })

    expect(dialog.queryByLabelText('Send the link by email')).toBeNull()
    fireEvent.click(dialog.getByRole('button', { name: 'Regenerate link' }))

    expect(await screen.findByText('Email sent')).toBeTruthy()
    expect(screen.getByText(/The link is not shown here because it opens details you do not have access to/)).toBeTruthy()
    expect(screen.queryByLabelText('Submission link')).toBeNull()
    expect(api.writes()[0]!.body).toEqual({ sendEmail: true })
  })

  it('without full access and a failed email it says the old link no longer works and a colleague must make a new one', async () => {
    const { dialog } = await regenerate(without('sensitive_data.read'), { submissionUrl: null, email: 'Failed' })

    fireEvent.click(dialog.getByRole('button', { name: 'Regenerate link' }))

    expect(await screen.findByText('The email could not be sent')).toBeTruthy()
    expect(screen.getByText(/the old link no longer works\. Ask a colleague with full access to make a new link\./)).toBeTruthy()
  })
})

describe('AC-31.20 a blocked approval names what is missing', () => {
  async function openReview(permissions: readonly PermissionKey[], status: 'PendingReview' | 'Invited' = 'PendingReview') {
    signInAs('Admin', permissions)
    serveDetail(detailOf({ status }))
    renderApp(`/app/candidates/${candidateId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })
  }

  it.each([
    ['pay.read', 'pay rates'],
    ['health.read', 'health answers'],
    ['sensitive_data.read', 'personal, tax and bank details'],
  ] as const)('lacking only %s the page says it has no access to %s', async (lacking, expected) => {
    await openReview(without(lacking))

    const alert = await screen.findByText('You cannot approve this candidate')
    expect(alert.parentElement!.textContent).toContain(`You do not have access to ${expected}`)
    expect(alert.parentElement!.textContent).toContain('Ask a colleague with full access to approve.')
    expect(screen.queryByRole('button', { name: 'Approve & Generate Contract' })).toBeNull()
  })

  it('joins two missing groups with "and" and three with commas', async () => {
    await openReview(without('sensitive_data.read', 'health.read'))
    expect((await screen.findByText(/You do not have access to/)).textContent).toContain('personal, tax and bank details and health answers.')
  })

  it('joins all three', async () => {
    await openReview(without('sensitive_data.read', 'health.read', 'pay.read'))
    expect((await screen.findByText(/You do not have access to/)).textContent).toContain('personal, tax and bank details, health answers and pay rates.')
  })

  it('shows nothing with full access', async () => {
    await openReview(permissionsOf.Admin)
    expect(screen.queryByText('You cannot approve this candidate')).toBeNull()
  })

  it('shows nothing when the candidate is not in review', async () => {
    await openReview(without('pay.read'), 'Invited')
    expect(screen.queryByText('You cannot approve this candidate')).toBeNull()
  })

  it('shows nothing to a member who cannot manage candidates', async () => {
    await openReview(without('pay.read', 'candidates.manage'))
    expect(screen.queryByText('You cannot approve this candidate')).toBeNull()
  })
})

describe('AC-31.19 edit employee without sensitive_data.read', () => {
  async function openSheet(permissions: readonly PermissionKey[], withheld: ('Personal' | 'Health' | 'Pay')[]) {
    signInAs('Admin', permissions)
    const api = serveEmployeeDetail(employeeDetailOf(withheld.length ? { dateOfBirthMasked: null, addressMasked: null, withheld } : {}))
    renderApp(`/app/employees/${employeeId}`)
    fireEvent.click(await screen.findByRole('button', { name: 'Edit profile' }))
    return { api, sheet: within(await screen.findByRole('dialog', { name: 'Edit profile' })) }
  }

  it('leaves out date of birth and address, says saving keeps the stored values, and sends null for both', async () => {
    const { api, sheet } = await openSheet(without('sensitive_data.read'), ['Personal'])

    expect(sheet.queryByLabelText('Date of birth (optional)')).toBeNull()
    expect(sheet.queryByLabelText('Address (optional)')).toBeNull()
    expect(sheet.getByText('Date of birth and address')).toBeTruthy()
    expect(sheet.getByText(noAccess)).toBeTruthy()
    expect(sheet.getByText('Saving keeps the stored values.')).toBeTruthy()
    expect(sheet.getByLabelText('Full name')).toBeTruthy()

    fireEvent.click(sheet.getByRole('button', { name: 'Save changes' }))

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ fullName: 'Noor Khan', dateOfBirth: null, address: null, phone: '021 555 0100' })
  })

  it('AC-31.14 with the permission both fields are offered and sent as before', async () => {
    const { api, sheet } = await openSheet(permissionsOf.Admin, [])

    expect((await sheet.findByLabelText<HTMLInputElement>('Date of birth (optional)')).value).toBe('1990-04-02')
    expect(sheet.getByLabelText<HTMLInputElement>('Address (optional)').value).toBe('1 Queen Street, Auckland')
    expect(sheet.queryByText('Saving keeps the stored values.')).toBeNull()

    fireEvent.click(sheet.getByRole('button', { name: 'Save changes' }))

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ dateOfBirth: '1990-04-02', address: '1 Queen Street, Auckland' })
  })

  it('withholding Health or Pay alone does not change the form', async () => {
    const { sheet } = await openSheet(without('health.read', 'pay.read'), ['Health', 'Pay'])

    expect(await sheet.findByLabelText('Date of birth (optional)')).toBeTruthy()
    expect(sheet.queryByText(noAccess)).toBeNull()
  })
})
