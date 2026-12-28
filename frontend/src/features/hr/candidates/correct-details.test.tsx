import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'
import type { PermissionKey } from '@/api/me-api'
import type { CandidateDetail } from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const without = (lacking: PermissionKey) => permissionsOf.Admin.filter((permission) => permission !== lacking)
type Write = Parameters<typeof serveDetail>[1]
const saved =
  (link: unknown = null): Write =>
  () => ({ status: 200, body: { candidate: detailOf({ status: 'Invited', email: 'new@example.com' }), link } })
const issued = { submissionUrl: 'https://example.test/onboard/corrected', expiresAt: '2026-12-10T00:00:00Z', email: 'Sent' }

async function openSheet(write: Write = saved(), over: Partial<CandidateDetail> = {}) {
  const api = serveDetail(detailOf({ status: 'Invited', ...over }), write)
  renderApp(`/app/candidates/${detailId}`)
  await screen.findByRole('heading', { name: 'Ada Lovelace' })
  fireEvent.click(screen.getByRole('button', { name: 'Correct details' }))
  return { api, sheet: within(await screen.findByRole('dialog', { name: 'Correct details' })) }
}
type Sheet = Pick<typeof screen, 'getByLabelText' | 'getByRole'>
const set = (sheet: Sheet, label: string, value: string) => fireEvent.change(sheet.getByLabelText(label), { target: { value } })
const save = (sheet: Sheet) => fireEvent.click(sheet.getByRole('button', { name: 'Save changes' }))
const payLabel = 'Pay rate (NZD per hour, optional)'

describe('correct details', () => {
  it.each(['PendingReview', 'ContractReady', 'ContractSigned', 'Closed'] as const)('AC-46.21 is not offered for %s', async (status) => {
    serveDetail(detailOf({ status }))
    renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    expect(screen.queryByRole('button', { name: 'Correct details' })).toBeNull()
  })

  it('AC-46.15 starts from the invitation and saves; an empty pay rate is left unchanged', async () => {
    const { api, sheet } = await openSheet()

    expect(sheet.getByLabelText<HTMLInputElement>('Email').value).toBe('ada@example.com')
    expect(sheet.getByLabelText<HTMLInputElement>(payLabel).value).toBe('')
    set(sheet, 'Job role', 'Forklift operator')
    save(sheet)

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()[0]!.method).toBe('PUT')
    expect(api.writes()[0]!.path).toBe(`/api/admin/candidates/${detailId}/invitation`)
    expect(api.writes()[0]!.body).toEqual({ fullName: 'Ada Lovelace', email: 'ada@example.com', positionTitle: 'Forklift operator', payRate: null, startDate: '2026-12-14' })
  })

  it('AC-46.16 warns that the old link stops, then shows the result of the new one', async () => {
    const { api, sheet } = await openSheet(saved(issued))
    expect(sheet.queryByText('The old link stops working')).toBeNull()

    set(sheet, 'Email', 'new@example.com')
    expect(sheet.getByText('The old link stops working')).toBeTruthy()
    expect(sheet.queryByText('The candidate has already entered details')).toBeNull()
    set(sheet, payLabel, '31.5')
    save(sheet)

    const shown = within(await screen.findByRole('dialog', { name: 'Details corrected' }))
    expect(shown.getByText('The link was sent to new@example.com.')).toBeTruthy()
    expect(shown.getByLabelText<HTMLInputElement>('Submission link').value).toBe(issued.submissionUrl)
    expect(api.writes()[0]!.body).toMatchObject({ email: 'new@example.com', payRate: 31.5 })
    fireEvent.click(shown.getByRole('button', { name: 'Done' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })

  it('AC-46.18 says that entered details stay when the email changes', async () => {
    const { sheet } = await openSheet(saved(), { hasEnteredDetails: true })

    set(sheet, 'Email', 'new@example.com')

    expect(sheet.getByText('The candidate has already entered details')).toBeTruthy()
    expect(sheet.getByText(/close this candidate and invite the right person instead/)).toBeTruthy()
  })

  it.each(['sensitive_data.read', 'health.read', 'pay.read'] as const)('AC-46.18 without %s the email of a started candidate is locked', async (lacking) => {
    signInAs('Admin', without(lacking))
    const { sheet } = await openSheet(saved(), { hasEnteredDetails: true })

    expect(sheet.getByLabelText<HTMLInputElement>('Email').disabled).toBe(true)
    expect(sheet.getByText(/Changing the email needs access to personal, health and pay details/)).toBeTruthy()
    expect(sheet.queryByText(/leads to the agreement with the pay rate/)).toBeNull()
  })

  it('AC-46.18 without full access an untouched candidate has an open email field', async () => {
    signInAs('Admin', without('health.read'))
    const { sheet } = await openSheet()

    expect(sheet.getByLabelText<HTMLInputElement>('Email').disabled).toBe(false)
  })

  it('AC-46.35 without pay.read the email is locked, also for an untouched candidate, and is sent unchanged', async () => {
    signInAs('Admin', without('pay.read'))
    const { api, sheet } = await openSheet()

    expect(sheet.getByLabelText<HTMLInputElement>('Email').disabled).toBe(true)
    expect(sheet.getByText('Changing the email needs access to pay details, because the new link leads to the agreement with the pay rate.')).toBeTruthy()
    expect(sheet.getByLabelText<HTMLInputElement>('Job role').disabled).toBe(false)
    set(sheet, 'Job role', 'Forklift operator')
    save(sheet)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ email: 'ada@example.com', positionTitle: 'Forklift operator' })
  })

  it('AC-46.19 without pay.read there is no pay rate field and none is sent', async () => {
    signInAs('Admin', without('pay.read'))
    const { api, sheet } = await openSheet()

    expect(sheet.queryByLabelText(payLabel)).toBeNull()
    save(sheet)

    await waitFor(() => expect(api.writes()).toHaveLength(1))
    expect(api.writes()[0]!.body).toMatchObject({ payRate: null })
  })

  it('AC-46.15 checks the fields before asking the server', async () => {
    const { api, sheet } = await openSheet()

    set(sheet, 'Preferred name', ' ')
    set(sheet, 'Email', 'nope')
    set(sheet, 'Job role', '')
    set(sheet, payLabel, '0')
    save(sheet)

    expect(await sheet.findByText('Preferred name is required.')).toBeTruthy()
    expect(sheet.getByText('Enter a valid email address.')).toBeTruthy()
    expect(sheet.getByText('Job role is required.')).toBeTruthy()
    expect(sheet.getByText('Pay rate must be greater than 0.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)
  })

  it.each([
    ['AC-46.17', 409, 'email', 'Email'],
    ['AC-46.15', 400, 'startDate', 'Start date'],
    ['AC-46.15', 400, 'fullName', 'Preferred name'],
  ])('%s shows a %s under %s', async (_ac, status, field, label) => {
    const { sheet } = await openSheet(() => ({ status, body: { title: 'No', errors: { [field]: ['Server says no.'] } } }))

    save(sheet)

    expect(await sheet.findByText('Server says no.')).toBeTruthy()
    expect(sheet.getByLabelText(label).getAttribute('aria-invalid')).toBe('true')
  })

  it('AC-46.18 shows a 403 in the sheet', async () => {
    const { sheet } = await openSheet(() => ({ status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } }))

    save(sheet)

    expect((await sheet.findByRole('alert')).textContent).toBe('You do not have permission to do this.')
  })

  it('AC-46.21 on a 409 for the status closes the sheet and shows the message', async () => {
    const { sheet } = await openSheet(() => ({ status: 409, body: { title: 'Conflict', errors: { status: ['The candidate is no longer invited.'] } } }))

    save(sheet)

    expect((await screen.findByRole('alert')).textContent).toBe('The candidate is no longer invited.')
    expect(screen.queryByRole('dialog')).toBeNull()
  })
})
