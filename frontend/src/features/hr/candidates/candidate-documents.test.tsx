import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'
import { formatSize } from '@/features/hr/shared/documents-section'
import type { CandidateDetail, CandidateDocument, CandidateStatus } from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})
afterEach(() => vi.restoreAllMocks())

const passport: CandidateDocument = {
  id: 'doc-1',
  documentTypeId: 2,
  documentTypeCode: 'IdDocs',
  originalFileName: 'passport.pdf',
  sizeBytes: 2048,
  createdAt: '2026-12-02T00:00:00Z',
  updatedAt: '2026-12-02T00:00:00Z',
}

async function open(status: CandidateStatus, over: Partial<CandidateDetail> = {}, write?: Parameters<typeof serveDetail>[1]) {
  const api = serveDetail(detailOf({ status, ...over }), write)
  renderApp(`/app/candidates/${detailId}`)
  await screen.findByRole('heading', { name: 'Ada Lovelace' })
  return api
}

const pdf = (name = 'cv.pdf', size = 1024) => {
  const file = new File(['%PDF-1.4'], name, { type: 'application/pdf' })
  Object.defineProperty(file, 'size', { value: size })
  return file
}
const choose = (file: File) =>
  fireEvent.change(screen.getByLabelText('PDF file'), { target: { files: [file] } })
const upload = () => fireEvent.click(screen.getByRole('button', { name: 'Upload' }))

describe('formatSize', () => {
  it('uses bytes, KB and MB', () => {
    expect(formatSize(512)).toBe('512 B')
    expect(formatSize('2048')).toBe('2.0 KB')
    expect(formatSize(5 * 1024 * 1024)).toBe('5.0 MB')
  })
})

describe('document list', () => {
  it('shows type, file name, size and upload time', async () => {
    await open('PendingReview', { documents: [passport] })

    const row = within(screen.getByRole('row', { name: /passport\.pdf/ }))
    expect(row.getByText('ID documents')).toBeTruthy()
    expect(row.getByText('2.0 KB')).toBeTruthy()
    expect(row.getByText(/^2 Dec 2026, 1:00\spm$/)).toBeTruthy()
  })

  it('downloads through the API and saves the file under its original name', async () => {
    const createObjectURL = vi.fn(() => 'blob:pdf')
    const revokeObjectURL = vi.fn()
    Object.assign(URL, { createObjectURL, revokeObjectURL })
    let saved: string | undefined
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved = this.download
    })
    const api = await open('PendingReview', { documents: [passport] })

    fireEvent.click(screen.getByRole('button', { name: 'Download passport.pdf' }))

    await waitFor(() => expect(saved).toBe('passport.pdf'))
    expect(createObjectURL).toHaveBeenCalledOnce()
    await waitFor(() => expect(revokeObjectURL).toHaveBeenCalledWith('blob:pdf'), { timeout: 3000 })
    expect(api.calls.some((call) => call.path === '/api/admin/documents/doc-1/content')).toBe(true)
    // AC-41.9 / AC-41.15: a download writes an entry, so the view log is read again.
    await waitFor(() => expect(api.calls.filter((call) => call.path.endsWith('/sensitive-views'))).toHaveLength(2))
    const request = vi.mocked(fetch).mock.calls.map((call) => call[0] as Request).find((r) => r.url.endsWith('/documents/doc-1/content'))!
    expect(request.headers.get('Authorization')).toBe('Bearer token-123')
  })

  it('reports a failed download', async () => {
    const api = await open('PendingReview', { documents: [passport] })
    const fetchMock = vi.mocked(fetch)
    const original = fetchMock.getMockImplementation()!
    fetchMock.mockImplementation(async (input, init) =>
      new URL((input as Request).url).pathname.endsWith('/content')
        ? new Response(JSON.stringify({ title: 'Not found' }), { status: 404, headers: { 'Content-Type': 'application/json' } })
        : original(input, init),
    )

    fireEvent.click(screen.getByRole('button', { name: 'Download passport.pdf' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Could not download passport.pdf. Please try again.')
    expect(api.calls).not.toHaveLength(0)
  })
})

describe('upload', () => {
  it.each<[CandidateStatus, boolean]>([
    ['Invited', false],
    ['PendingReview', true],
    ['ContractReady', true],
  ])('is offered for %s: %s', async (status, offered) => {
    await open(status)
    expect(!!screen.queryByRole('button', { name: 'Upload' })).toBe(offered)
  })

  it('says that uploading an existing type replaces it and lists the eight types', async () => {
    await open('PendingReview')

    expect(screen.getByText(/replaces it/)).toBeTruthy()
    const options = within(screen.getByLabelText('Document type')).getAllByRole('option')
    expect(options.map((option) => option.textContent)).toEqual([
      'Candidate documents',
      'ID documents',
      'Employment contracts',
      'Signed contracts',
      'Health and safety documents',
      'Qualifications',
      'Other',
      'Right to work proof',
    ])
  })

  it('rejects a missing file, a non-PDF and a file over 10 MB without calling the API', async () => {
    const api = await open('PendingReview')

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

  it('uploads a PDF of exactly 10 MB with the chosen type and shows the new document', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const api = await open('ReadyForActivation', {}, () => {
      api.set(detailOf({ status: 'ReadyForActivation', documents: [{ ...passport, id: 'doc-2', documentTypeId: 6, originalFileName: 'cv.pdf' }] }))
      return { status: 201, body: passport }
    })

    fireEvent.change(screen.getByLabelText('Document type'), { target: { value: '6' } })
    choose(pdf('cv.pdf', 10 * 1024 * 1024))
    upload()

    expect(await screen.findByRole('row', { name: /cv\.pdf/ })).toBeTruthy()
    // A Ready for activation candidate also shows an info alert (another status region): find the upload message by its text.
    const uploaded = screen.getByText('Uploaded cv.pdf.')
    expect(uploaded.getAttribute('role')).toBe('status')
    expect(uploaded.textContent).toBe('Uploaded cv.pdf.')
    const write = api.writes()[0]!
    expect(write.path).toBe(`/api/admin/candidates/${detailId}/documents`)
    expect(write.body).toMatchObject({ documentTypeId: '6' })
    // jsdom's File is not serialised faithfully by Node's Request, so check what the client appended.
    expect(append).toHaveBeenCalledWith('file', expect.objectContaining({ name: 'cv.pdf' }), 'cv.pdf')
    expect(append).toHaveBeenCalledWith('documentTypeId', '6')
  })

  it('accepts a JPEG or PNG only for the right to work proof and says so', async () => {
    const api = await open('PendingReview', {}, () => ({ status: 201, body: passport }))
    const photo = () => new File(['x'], 'visa.jpg', { type: 'image/jpeg' })

    expect(screen.getByLabelText<HTMLInputElement>('PDF file').accept).toBe('application/pdf,.pdf')
    choose(photo())
    upload()
    expect((await screen.findByRole('alert')).textContent).toBe('Only PDF files are accepted.')

    fireEvent.change(screen.getByLabelText('Document type'), { target: { value: '8' } })
    const input = screen.getByLabelText<HTMLInputElement>('File')
    expect(input.accept).toContain('image/jpeg')
    expect(screen.getByText('PDF, JPEG or PNG, up to 10 MB')).toBeTruthy()
    fireEvent.change(input, { target: { files: [] } })

    upload()
    expect((await screen.findByRole('alert')).textContent).toBe('Choose a PDF, JPEG or PNG file.')
    fireEvent.change(input, { target: { files: [new File(['x'], 'notes.txt', { type: 'text/plain' })] } })
    upload()
    expect((await screen.findByRole('alert')).textContent).toBe('Only PDF, JPEG or PNG files are accepted.')
    expect(api.writes()).toHaveLength(0)

    fireEvent.change(input, { target: { files: [photo()] } })
    upload()
    expect((await screen.findByRole('status')).textContent).toBe('Uploaded visa.jpg.')
    expect(api.writes()).toHaveLength(1)
  })

  it('shows the server message when the upload is refused', async () => {
    await open('PendingReview', {}, () => ({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['The candidate has already been converted to an employee.'] } },
    }))

    choose(pdf())
    upload()

    expect((await screen.findByRole('alert')).textContent).toBe('The candidate has already been converted to an employee.')
  })
})
