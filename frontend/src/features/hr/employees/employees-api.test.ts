import { beforeEach, describe, expect, it, vi } from 'vitest'
import { EmployeeApiError } from '@/api/employee-api-error'
import { listEmployeeChoices, listEmployees } from '@/api/employees-list-api'
import { getAccessToken } from '@/auth/userManager'
import { employeeDetailOf, noor } from '@/test/employees'
import { mockApiResponse } from '@/test/render-app'
import { toDefaults, toRequest } from './employee-schema'
import { getEmployee, updateEmployee, uploadEmployeeDocument } from './employees-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function failure(call: Promise<unknown>): Promise<EmployeeApiError> {
  const error = await call.then(
    () => undefined,
    (reason: unknown) => reason,
  )
  expect(error).toBeInstanceOf(EmployeeApiError)
  return error as EmployeeApiError
}

function lastRequest() {
  return vi.mocked(fetch).mock.calls.at(-1)![0] as Request
}

describe('listEmployees', () => {
  it('returns the page and sends no filter by default', async () => {
    mockApiResponse(200, { items: [noor] })

    expect(await listEmployees()).toEqual({ items: [noor] })
    expect(new URL(lastRequest().url).search).toBe('')
    expect(lastRequest().headers.get('Authorization')).toBe('Bearer token-123')
  })

  it('throws an EmployeeApiError for a failed call', async () => {
    mockApiResponse(500, { status: 500, title: 'Server error' })

    const error = await failure(listEmployees())

    expect(error.message).toBe('Server error')
    expect(error.status).toBe(500)
    expect(error.fieldErrors).toEqual({})
  })
})

describe('listEmployeeChoices', () => {
  it('AC-52.13 asks the choices address and reports a failed call', async () => {
    mockApiResponse(200, [])
    expect(await listEmployeeChoices()).toEqual([])
    expect(new URL(lastRequest().url).pathname).toBe('/api/admin/employees/choices')

    mockApiResponse(403, { status: 403, title: 'Forbidden' })
    expect((await failure(listEmployeeChoices())).status).toBe(403)
  })
})

describe('getEmployee', () => {
  it('returns the employee asked for', async () => {
    mockApiResponse(200, { ...noor, history: [] })

    expect(await getEmployee(noor.id)).toMatchObject({ id: noor.id })
    expect(new URL(lastRequest().url).pathname).toBe(`/api/admin/employees/${noor.id}`)
  })

  it('reports a missing employee with status 404', async () => {
    mockApiResponse(404, { status: 404, title: 'Not found' })

    const error = await failure(getEmployee(noor.id))

    expect(error.status).toBe(404)
  })

  it('falls back to a generic message when the answer has no body', async () => {
    mockApiResponse(502)

    expect((await failure(getEmployee(noor.id))).message).toBe('The request failed')
  })
})

describe('updateEmployee', () => {
  it('PUTs the whole profile and returns the detail', async () => {
    const detail = employeeDetailOf()
    mockApiResponse(200, detail)
    const body = toRequest(toDefaults(detail))

    expect(await updateEmployee(noor.id, body)).toEqual(detail)
    expect(lastRequest().method).toBe('PUT')
    expect(new URL(lastRequest().url).pathname).toBe(`/api/admin/employees/${noor.id}`)
    expect(await lastRequest().json()).toEqual(body)
  })

  it('throws with the field errors of a 400', async () => {
    mockApiResponse(400, { title: 'Bad', errors: { email: ['Enter a valid email address.'] } })

    const error = await failure(updateEmployee(noor.id, toRequest(toDefaults(employeeDetailOf()))))
    expect(error.status).toBe(400)
    expect(error.fieldErrors).toEqual({ email: ['Enter a valid email address.'] })
  })
})

describe('uploadEmployeeDocument', () => {
  it('POSTs a multipart body with the file and the type', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    mockApiResponse(201, { id: 'doc-1' })
    const file = new File(['%PDF-1.4'], 'id.pdf', { type: 'application/pdf' })

    await uploadEmployeeDocument(noor.id, 2, file)

    expect(lastRequest().method).toBe('POST')
    expect(new URL(lastRequest().url).pathname).toBe(`/api/admin/employees/${noor.id}/documents`)
    expect(append).toHaveBeenCalledWith('file', file, 'id.pdf')
    expect(append).toHaveBeenCalledWith('documentTypeId', '2')
    append.mockRestore()
  })

  it('throws with the status and the server message', async () => {
    mockApiResponse(400, { title: 'Bad', errors: { documentTypeId: ['This document type cannot be uploaded for an employee.'] } })

    const error = await failure(uploadEmployeeDocument(noor.id, 3, new File(['x'], 'a.pdf')))
    expect(error.fieldErrors.documentTypeId?.[0]).toBe('This document type cannot be uploaded for an employee.')
  })
})
