import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi } from '@/test/render-app'
import { employeeDetailKey } from '@/api/query-keys'
import { contractOf } from './contract-fixtures'
import { contractsKey } from './contracts-api'
import { UploadContractDialog } from './upload-contract-dialog'

vi.mock('@/auth/userManager')

afterEach(() => vi.restoreAllMocks())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

function setup(reply: Reply = { status: 201, body: contractOf() }) {
  const posts: { path: string; body: unknown }[] = []
  mockApi((_method, url, body) => {
    posts.push({ path: url.pathname, body })
    return reply
  })
  const queryClient = new QueryClient()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={queryClient}>
      <UploadContractDialog employeeId="e-1" onClose={onClose} />
    </QueryClientProvider>,
  )
  return { posts, invalidate, onClose }
}

const dialog = () => within(screen.getByRole('dialog', { name: 'Upload contract' }))
const title = (value: string) => fireEvent.change(dialog().getByLabelText('Title'), { target: { value } })
const choose = (file: File) => fireEvent.change(dialog().getByLabelText('PDF file'), { target: { files: [file] } })
const submit = () => fireEvent.click(dialog().getByRole('button', { name: 'Upload' }))
const pdf = (name = 'agreement.pdf', size = 1024) => {
  const file = new File(['%PDF-1.4'], name, { type: 'application/pdf' })
  Object.defineProperty(file, 'size', { value: size })
  return file
}

describe('AC-04.1 upload contract dialog', () => {
  it('uploads the title and the PDF, refreshes the contracts and closes', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { posts, invalidate, onClose } = setup()
    const file = pdf()
    title('Employment agreement')
    choose(file)
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts.map((p) => p.path)).toEqual(['/api/admin/employees/e-1/contracts'])
    expect(append).toHaveBeenCalledWith('title', 'Employment agreement')
    expect(append).toHaveBeenCalledWith('file', file, 'agreement.pdf')
    expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toContainEqual(contractsKey('e-1'))
    expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toContainEqual(employeeDetailKey('e-1'))
  })

  it('accepts a title of exactly 200 characters', async () => {
    const { posts, onClose } = setup()
    title('x'.repeat(200))
    choose(pdf())
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts).toHaveLength(1)
  })
})

describe('AC-04.2 upload validation', () => {
  it('rejects a blank title and a missing file without calling the server', async () => {
    const { posts } = setup()
    title('   ')
    submit()

    expect(await dialog().findByText('Title is required.')).toBeTruthy()
    expect(dialog().getByText('Choose a PDF file.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('rejects a title over 200 characters', async () => {
    const { posts } = setup()
    title('x'.repeat(201))
    choose(pdf())
    submit()

    expect(await dialog().findByText('Title must be 200 characters or fewer.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('rejects a non-PDF and a file over 10 MB', async () => {
    const { posts } = setup()
    title('Agreement')
    choose(new File(['hi'], 'notes.txt', { type: 'text/plain' }))
    submit()
    expect(await dialog().findByText('Only PDF files are accepted.')).toBeTruthy()

    choose(pdf('big.pdf', 10 * 1024 * 1024 + 1))
    submit()
    expect(await dialog().findByText('The file must be 10 MB or smaller.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('puts the server field errors of a 400 on the title and the file', async () => {
    const { onClose } = setup({
      status: 400,
      body: { title: 'Bad', errors: { title: ['Title is too long.'], file: ['The file is not a PDF.'] } },
    })
    title('Agreement')
    choose(pdf())
    submit()

    expect(await dialog().findByText('Title is too long.')).toBeTruthy()
    expect(dialog().getByText('The file is not a PDF.')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
  })

  it('shows the 409 status message at form level and refreshes the list', async () => {
    const { invalidate, onClose } = setup({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['Contracts cannot be added for this employee.'] } },
    })
    title('Agreement')
    choose(pdf())
    submit()

    expect(await dialog().findByText('Contracts cannot be added for this employee.')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
    expect(invalidate).toHaveBeenCalled()
  })

  it('shows a generic message on 404', async () => {
    setup({ status: 404, body: { title: 'Not found' } })
    title('Agreement')
    choose(pdf())
    submit()

    expect(await dialog().findByText('The action failed. Please try again.')).toBeTruthy()
  })
})
