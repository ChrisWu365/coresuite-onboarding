import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { hsDocumentDetailKey, hsDocumentsQueryKey } from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import { mockApi } from '@/test/render-app'
import { hsDocumentOf } from './hs-document-fixtures'
import { PublishVersionDialog } from './publish-version-dialog'

vi.mock('@/auth/userManager')

afterEach(() => vi.restoreAllMocks())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

function setup(reply: Reply = { status: 200, body: hsDocumentOf({ currentVersion: 3 }) }) {
  const posts: string[] = []
  mockApi((_method, url) => {
    posts.push(url.pathname)
    return reply
  })
  const queryClient = new QueryClient()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={queryClient}>
      <PublishVersionDialog hsDocumentId="h-1" nextVersion={3} onClose={onClose} />
    </QueryClientProvider>,
  )
  return { posts, invalidate, onClose }
}

const dialog = () => within(screen.getByRole('dialog', { name: 'Publish new version' }))
const choose = (file: File) => fireEvent.change(dialog().getByLabelText('PDF file'), { target: { files: [file] } })
const submit = () => fireEvent.click(dialog().getByRole('button', { name: 'Publish' }))
const pdf = (name = 'fire-v3.pdf', size = 1024) => {
  const file = new File(['%PDF-1.4'], name, { type: 'application/pdf' })
  Object.defineProperty(file, 'size', { value: size })
  return file
}

describe('AC-05.2 publish a new version', () => {
  it('names the next version, posts the PDF, refreshes detail and list, and closes', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { posts, invalidate, onClose } = setup()
    expect(dialog().getByText(/This becomes version 3/)).toBeTruthy()
    const file = pdf()
    choose(file)
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts).toEqual(['/api/admin/hs-documents/h-1/versions'])
    expect(append).toHaveBeenCalledWith('file', file, 'fire-v3.pdf')
    const keys = invalidate.mock.calls.map(([filters]) => filters?.queryKey)
    expect(keys).toContainEqual(hsDocumentDetailKey('h-1'))
    expect(keys).toContainEqual(hsDocumentsQueryKey)
  })
})

describe('AC-05.3 publish validation', () => {
  it('rejects a missing file, a non-PDF and a file over 10 MB without calling the server', async () => {
    const { posts } = setup()
    submit()
    expect(await dialog().findByText('Choose a PDF file.')).toBeTruthy()

    choose(new File(['hi'], 'notes.txt', { type: 'text/plain' }))
    submit()
    expect(await dialog().findByText('Only PDF files are accepted.')).toBeTruthy()

    choose(pdf('big.pdf', 10 * 1024 * 1024 + 1))
    submit()
    expect(await dialog().findByText('The file must be 10 MB or smaller.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('puts the server file error of a 400 on the file field', async () => {
    const { onClose } = setup({ status: 400, body: { title: 'Bad', errors: { file: ['The file is not a PDF.'] } } })
    choose(pdf())
    submit()

    expect(await dialog().findByText('The file is not a PDF.')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
  })
})

describe('AC-05.19 publish refused', () => {
  it('shows the 409 message, keeps the dialog open and refreshes the page behind it', async () => {
    const { invalidate, onClose } = setup({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['An inactive H&S document accepts no new version.'] } },
    })
    choose(pdf())
    submit()

    expect(await dialog().findByText('An inactive H&S document accepts no new version.')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
    expect(invalidate).toHaveBeenCalled()
  })

  it('shows a generic message on 404', async () => {
    setup({ status: 404, body: { title: 'Not found' } })
    choose(pdf())
    submit()

    expect(await dialog().findByText('The action failed. Please try again.')).toBeTruthy()
  })
})
