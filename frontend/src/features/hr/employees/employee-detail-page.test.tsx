import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'
import * as saveBlob from '@/features/hr/shared/save-blob'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})
afterEach(() => vi.restoreAllMocks())

const passport = {
  id: 'doc-1',
  documentTypeId: 2,
  documentTypeCode: 'IdDocs',
  originalFileName: 'passport.pdf',
  sizeBytes: 2048,
  createdAt: '2026-12-02T00:00:00Z',
  updatedAt: '2026-12-02T00:00:00Z',
}

async function open(over: Parameters<typeof employeeDetailOf>[0] = {}, write?: Parameters<typeof serveEmployeeDetail>[1]) {
  const api = serveEmployeeDetail(employeeDetailOf(over), write)
  renderApp(`/app/employees/${detailId}`)
  await screen.findByRole('heading', { name: 'Noor Khan' })
  return api
}

describe('employee detail', () => {
  it('shows the summary, the personal fields, the candidate link, documents and history oldest first', async () => {
    await open({
      documents: [passport],
      history: [
        { action: 'ProfileUpdated', fromStatus: null, toStatus: null, reason: null, actor: 'admin', occurredAt: '2026-12-01T00:00:00Z' },
        { action: 'DocumentUploaded', fromStatus: null, toStatus: null, reason: 'IdDocs', actor: 'admin', occurredAt: '2026-12-02T00:00:00Z' },
        { action: 'SiteAssigned', fromStatus: null, toStatus: null, reason: 'Wellington', actor: 'admin', occurredAt: '2026-12-02T01:00:00Z' },
        { action: 'Mystery', fromStatus: null, toStatus: null, reason: 'why', actor: 'admin', occurredAt: '2026-12-03T00:00:00Z' },
      ],
    })

    expect(screen.getByText('Onboarding in progress')).toBeTruthy()
    expect(screen.getByText('noor@example.com')).toBeTruthy()
    expect(screen.getByText('Chef')).toBeTruthy()
    expect(screen.getByText('3 Dec 2026')).toBeTruthy()
    expect(screen.getByText('•• ••• 1990')).toBeTruthy() // AC-28.2
    expect(screen.getByText('021 555 0100')).toBeTruthy()
    expect(screen.getByText('•••, Auckland')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Show personal details' }))
    expect(await screen.findByText('2 Apr 1990')).toBeTruthy()
    expect(screen.getByText('1 Queen Street, Auckland')).toBeTruthy()
    expect(screen.getByText('Charles Babbage')).toBeTruthy()
    expect(screen.getByText('021 555 0199')).toBeTruthy()
    expect(screen.getByText('Friend')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Candidate record' }).getAttribute('href')).toBe(
      '/app/candidates/33333333-3333-4333-8333-333333333333',
    )
    expect(screen.getByRole('row', { name: /passport\.pdf/ }).textContent).toContain('ID documents')
    // AC-22.9: the panel shows the latest three events until "Show all".
    fireEvent.click(screen.getByRole('button', { name: 'Show all 4 events' }))
    const texts = within(screen.getByRole('list', { name: 'History' }))
      .getAllByRole('listitem')
      .map((item) => item.textContent ?? '')
    expect(texts[0]).toMatch(/^Profile updated1 Dec 2026/)
    expect(texts[1]).toMatch(/^Document uploadedDocument type: ID documents2 Dec 2026/)
    expect(texts[2]).toMatch(/^Assigned to a siteSite: Wellington/)
    expect(texts[3]).toMatch(/^MysteryReason: why/)
  })

  it('marks missing personal fields as not provided and shows empty lists', async () => {
    await open({ startDate: null, dateOfBirthMasked: null, phone: null, addressMasked: null })

    // The start date is no longer a field of its own: the header's subline simply omits it.
    expect(screen.getAllByText('Not provided').length).toBeGreaterThanOrEqual(3)
    expect(screen.getByText('No documents uploaded.')).toBeTruthy()
    expect(screen.getByText('No history yet.')).toBeTruthy()
  })

  it('shows "Employee not found" for a 404', async () => {
    mockApi(() => ({ status: 404, body: { title: 'Not Found' } }))
    renderApp(`/app/employees/${detailId}`)

    expect((await screen.findByRole('alert')).textContent).toBe('Employee not found')
  })

  it('shows a retry message for another failure, and a loading state first', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Boom' } }))
    renderApp(`/app/employees/${detailId}`)

    expect(await screen.findByText('Loading…')).toBeTruthy()
    expect((await screen.findByRole('alert')).textContent).toMatch(/Could not load the employee/)
  })

  it('retries a failed load and then shows the employee', async () => {
    let failing = true
    mockApi(() => (failing ? { status: 500, body: { title: 'Boom' } } : { status: 200, body: employeeDetailOf() }))
    renderApp(`/app/employees/${detailId}`)

    await screen.findByText(/Could not load the employee/)
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('heading', { name: 'Noor Khan' })).toBeTruthy()
  })

  it('downloads a document through the admin content endpoint', async () => {
    const save = vi.spyOn(saveBlob, 'saveBlob').mockImplementation(() => undefined)
    const api = await open({ documents: [passport] })

    fireEvent.click(screen.getByRole('button', { name: 'Download passport.pdf' }))

    await waitFor(() => expect(save).toHaveBeenCalled())
    expect(api.calls.some((call) => call.path === '/api/admin/documents/doc-1/content')).toBe(true)
    expect(save.mock.calls[0]![1]).toBe('passport.pdf')
  })

  it('shows an error when the download fails', async () => {
    await open({ documents: [passport] }, () => ({ status: 200 }))
    mockApi((_method, url) =>
      url.pathname.endsWith('/content') ? { status: 500, body: { title: 'x' } } : { status: 200, body: employeeDetailOf({ documents: [passport] }) },
    )

    fireEvent.click(screen.getByRole('button', { name: 'Download passport.pdf' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Could not download passport.pdf. Please try again.')
  })
})

const pdf = (name = 'cv.pdf', size = 1024) => {
  const file = new File(['%PDF-1.4'], name, { type: 'application/pdf' })
  Object.defineProperty(file, 'size', { value: size })
  return file
}
const choose = (file: File) => fireEvent.change(screen.getByLabelText('PDF file'), { target: { files: [file] } })
const upload = () => fireEvent.click(screen.getByRole('button', { name: 'Upload' }))

describe('AC-05.17 H&S section on the employee page', () => {
  it('renders the section with its empty state', async () => {
    await open()
    expect(await screen.findByText('No H&S documents assigned.')).toBeTruthy()
  })
})

describe('employee documents upload', () => {
  it('offers only the three employee types and says that uploads add a document', async () => {
    await open()

    expect(screen.getByText(/adds a new document/)).toBeTruthy()
    const options = within(screen.getByLabelText('Document type')).getAllByRole('option')
    expect(options.map((option) => option.textContent)).toEqual(['ID documents', 'Qualifications', 'Other'])
  })

  it('rejects a missing file, a non-PDF and a file over 10 MB without calling the API', async () => {
    const api = await open()

    upload()
    expect((await screen.findByRole('alert')).textContent).toBe('Choose a PDF file.')
    choose(new File(['hi'], 'notes.txt', { type: 'text/plain' }))
    upload()
    expect((await screen.findByRole('alert')).textContent).toBe('Only PDF files are accepted.')
    choose(pdf('big.pdf', 10 * 1024 * 1024 + 1))
    upload()
    expect((await screen.findByRole('alert')).textContent).toBe('The file must be 10 MB or smaller.')
    expect(api.writes()).toHaveLength(0)
  })

  it('uploads with the chosen type and shows the new document', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const api = await open({}, () => {
      api.set(employeeDetailOf({ documents: [{ ...passport, id: 'doc-2', documentTypeId: 6, originalFileName: 'cv.pdf' }] }))
      return { status: 201, body: passport }
    })

    fireEvent.change(screen.getByLabelText('Document type'), { target: { value: '6' } })
    choose(pdf('cv.pdf', 10 * 1024 * 1024))
    upload()

    expect(await screen.findByRole('row', { name: /cv\.pdf/ })).toBeTruthy()
    expect(screen.getByRole('status').textContent).toBe('Uploaded cv.pdf.')
    expect(api.writes()[0]!.path).toBe(`/api/admin/employees/${detailId}/documents`)
    expect(append).toHaveBeenCalledWith('documentTypeId', '6')
  })

  it('shows the server message when the upload is refused', async () => {
    await open({}, () => ({
      status: 400,
      body: { title: 'Bad', errors: { documentTypeId: ['This document type cannot be uploaded for an employee.'] } },
    }))

    choose(pdf())
    upload()

    expect((await screen.findByRole('alert')).textContent).toBe('This document type cannot be uploaded for an employee.')
  })
})


describe('empty values', () => {
  it('shows "Not provided" for an empty string as well as for null', async () => {
    await open({ phone: '', addressMasked: null })

    expect(screen.getAllByText('Not provided').length).toBeGreaterThanOrEqual(2)
    expect(screen.queryByText('021 555 0100')).toBeNull()
  })
})
