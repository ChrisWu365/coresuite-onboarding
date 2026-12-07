import { beforeEach, describe, expect, it, vi } from 'vitest'
import { passport, portalForm, servePortal, token } from '@/test/portal'
import {
  PortalApiError,
  getPortalForm,
  saveHealth,
  saveIdentity,
  saveRightToWork,
  saveTaxAndBank,
  submitPortalForm,
  uploadPortalDocument,
} from './portal-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
})

async function failure(call: () => Promise<unknown>): Promise<PortalApiError> {
  try {
    await call()
  } catch (error) {
    return error as PortalApiError
  }
  throw new Error('expected a failure')
}

describe('public portal API', () => {
  it('reads the form without an Authorization header', async () => {
    const calls = servePortal({ get: () => ({ status: 200, body: portalForm }) })

    expect(await getPortalForm(token)).toEqual(portalForm)

    expect(calls).toHaveLength(1)
    expect(calls[0]!.headers.get('Authorization')).toBeNull()
  })

  it('maps 404 to invalid, and 403 to the reason the server gives', async () => {
    servePortal({ get: () => ({ status: 404, body: { title: 'Not Found' } }) })
    expect((await failure(() => getPortalForm(token))).block).toBe('invalid')

    servePortal({ get: () => ({ status: 403, body: { title: 'Forbidden', reason: 'expired' } }) })
    expect((await failure(() => getPortalForm(token))).block).toBe('expired')

    servePortal({ get: () => ({ status: 403, body: { title: 'Forbidden', reason: 'locked' } }) })
    expect((await failure(() => getPortalForm(token))).block).toBe('locked')
  })

  it('treats other failures as not blocking, and keeps the 400 field errors', async () => {
    servePortal({ get: () => ({ status: 500 }), submit: () => ({ status: 400, body: { errors: { phone: ['Too long.'] } } }) })

    const server = await failure(() => getPortalForm(token))
    expect(server.block).toBeUndefined()
    expect(server.status).toBe(500)
    const invalid = await failure(() => submitPortalForm(token))
    expect(invalid.block).toBeUndefined()
    expect(invalid.fieldErrors).toEqual({ phone: ['Too long.'] })
  })

  it('AC-10.7 submits without a body and returns the outcome', async () => {
    const calls = servePortal({ submit: () => ({ status: 200, body: { status: 'PendingReview', submittedAt: '2026-12-03T00:00:00Z' } }) })

    expect(await submitPortalForm(token)).toEqual({ status: 'PendingReview', submittedAt: '2026-12-03T00:00:00Z' })

    expect(calls[0]!.method).toBe('POST')
    expect(calls[0]!.body).toBeUndefined()
    expect(calls[0]!.headers.get('Authorization')).toBeNull()
  })

  it.each([
    ['identity', () => saveIdentity(token, { legalFirstName: 'A', legalMiddleName: null, legalLastName: 'B', dateOfBirth: '1990-04-02', address: 'a', phone: 'p', emergencyContactName: 'n', emergencyContactRelationship: 'r', emergencyContactPhone: 'e' })],
    ['right-to-work', () => saveRightToWork(token, { status: 'WorkVisa', visaExpiryDate: '2030-01-01' })],
    ['tax-and-bank', () => saveTaxAndBank(token, { irdNumber: '49091850', taxCode: 'M', kiwiSaverStatus: 'OptOut', kiwiSaverRate: null, bankAccount: '12-3456-7890123-00' })],
    ['health', () => saveHealth(token, { communicableIllness: { yes: false, details: null }, skinCondition: { yes: false, details: null }, allergies: { yes: false, details: null }, chillerFitness: { yes: true, details: null }, manualLifting: { yes: true, details: null } })],
  ])('AC-10.5 saves the %s step with PUT, without any credential', async (path, save) => {
    const calls = servePortal({ step: () => ({ status: 200, body: { completedSteps: ['Identity'] } }) })

    expect(await save()).toEqual({ completedSteps: ['Identity'] })

    expect(calls[0]!.method).toBe('PUT')
    expect(calls[0]!.path).toBe(`/api/public/candidates/${token}/${path}`)
    expect(calls[0]!.headers.get('Authorization')).toBeNull()
  })

  it('AC-10.5 keeps the field errors of a rejected step and AC-10.6 maps a locked link', async () => {
    servePortal({ step: () => ({ status: 400, body: { errors: { irdNumber: ['This is not a valid IRD number.'] } } }) })
    const invalid = await failure(() => saveTaxAndBank(token, { irdNumber: '1', taxCode: 'M', kiwiSaverStatus: 'OptOut', kiwiSaverRate: null, bankAccount: 'x' }))
    expect(invalid.fieldErrors).toEqual({ irdNumber: ['This is not a valid IRD number.'] })
    expect(invalid.block).toBeUndefined()

    servePortal({ step: () => ({ status: 403, body: { reason: 'locked' } }) })
    expect((await failure(() => saveRightToWork(token, { status: 'NzCitizen', visaExpiryDate: null }))).block).toBe('locked')
  })

  it('uploads a file as multipart with the document type', async () => {
    const calls = servePortal({ upload: () => ({ status: 201, body: passport }) })
    const append = vi.spyOn(FormData.prototype, 'append')
    const file = new File(['%PDF-1.4'], 'passport.pdf', { type: 'application/pdf' })

    expect(await uploadPortalDocument(token, 2, file)).toEqual(passport)

    expect(append).toHaveBeenCalledWith('file', file, 'passport.pdf')
    expect(append).toHaveBeenCalledWith('documentTypeId', '2')
    expect(calls[0]!.headers.get('Authorization')).toBeNull()
    append.mockRestore()
  })

  it('reports a failed upload with its reason', async () => {
    servePortal({ upload: () => ({ status: 403, body: { reason: 'locked' } }) })
    const file = new File(['x'], 'a.pdf')
    expect((await failure(() => uploadPortalDocument(token, 1, file))).block).toBe('locked')
  })

  it('AC-02.38 gives a 429 the fixed message instead of the server detail', async () => {
    servePortal({ get: () => ({ status: 429, body: { title: 'Too Many Requests', detail: 'Rate limit exceeded for this client.' } }) })
    const error = await failure(() => getPortalForm(token))
    expect(error.status).toBe(429)
    expect(error.fieldErrors.status).toEqual(['Too many attempts. Please wait a minute and try again.'])
    expect(error.block).toBeUndefined()
  })
})
