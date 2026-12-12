import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import * as saveBlob from '@/features/hr/shared/save-blob'
import { fillQuiz } from '@/test/hs-quiz'
import { mockApi } from '@/test/render-app'
import { hsDocumentOf } from './hs-document-fixtures'
import { UploadHsDocumentDialog } from './upload-hs-document-dialog'

vi.mock('@/auth/userManager')

afterEach(() => vi.restoreAllMocks())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

function setup(reply: Reply = { status: 201, body: hsDocumentOf() }) {
  const posts: { path: string; body: unknown }[] = []
  mockApi((_method, url, body) => {
    posts.push({ path: url.pathname, body })
    return reply
  })
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={new QueryClient()}>
      <UploadHsDocumentDialog onClose={onClose} />
    </QueryClientProvider>,
  )
  return { posts, onClose }
}

const dialog = () => within(screen.getByRole('dialog', { name: 'Upload H&S document' }))
const title = (value: string) => fireEvent.change(dialog().getByLabelText('Title'), { target: { value } })
const choose = (file: File) => fireEvent.change(dialog().getByLabelText('File (PDF or Word)'), { target: { files: [file] } })
const submit = () => fireEvent.click(dialog().getByRole('button', { name: 'Upload' }))
const docx = (name = 'fire.docx') => new File(['PK'], name)

describe('AC-20.8 sample document in the dialog', () => {
  it('AC-20.8 offers the sample download and calls the sample endpoint', async () => {
    vi.spyOn(saveBlob, 'saveBlob').mockImplementation(() => undefined)
    const { posts } = setup({ status: 200, body: {} })

    fireEvent.click(dialog().getByRole('button', { name: 'Download sample document' }))

    await waitFor(() => expect(posts).toEqual([{ path: '/api/admin/hs-documents/sample', body: undefined }]))
  })

  it('AC-20.8 shows the sample-wording refusal (400) under the file field and keeps the dialog open', async () => {
    const { onClose } = setup({
      status: 400,
      body: { title: 'Bad', errors: { file: ['The file still contains the sample wording. Replace it with your own reviewed wording.'] } },
    })
    title('Fire safety')
    choose(docx())
    fillQuiz(dialog())
    submit()

    const message = await dialog().findByText(/still contains the sample wording/)
    expect(message.closest('div')?.querySelector('#hs-file')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
  })
})
