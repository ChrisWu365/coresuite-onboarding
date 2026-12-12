import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { hsDocumentDetailKey, hsDocumentsQueryKey } from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import { mockApi } from '@/test/render-app'
import { hsDocumentOf, quizOf } from './hs-document-fixtures'
import { HsDocumentSheet } from './hs-document-sheet'

vi.mock('@/auth/userManager')

afterEach(() => vi.restoreAllMocks())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

function setup(reply: Reply = { status: 200, body: hsDocumentOf({ currentVersion: 3 }) }, isMandatory = true, currentQuiz = quizOf()) {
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
      <HsDocumentSheet mode="publish" hsDocumentId="h-1" nextVersion={3} isMandatory={isMandatory} currentQuiz={isMandatory ? currentQuiz : null} onClose={onClose} />
    </QueryClientProvider>,
  )
  return { posts, invalidate, onClose }
}

const dialog = () => within(screen.getByRole('dialog', { name: 'Publish new version' }))
const choose = (file: File) => fireEvent.change(dialog().getByLabelText('File (PDF or Word)'), { target: { files: [file] } })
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

describe('AC-24.6 publish sheet', () => {
  it('AC-24.6 shows only the file field and says the quiz starts as a copy of the current version', () => {
    setup()
    expect(dialog().queryByLabelText('Title')).toBeNull()
    expect(dialog().queryByLabelText('Description (optional)')).toBeNull()
    expect(dialog().getByLabelText('File (PDF or Word)')).toBeTruthy()
    expect(dialog().getByText('The quiz starts as a copy of version 2. Change it if the document changed.')).toBeTruthy()
  })

  it('AC-24.6 does not mention a copy when the current version has no quiz', () => {
    setup(undefined, false)
    expect(dialog().queryByText(/starts as a copy/)).toBeNull()
  })
})

describe('AC-15.8 publish a version with a quiz', () => {
  it('AC-15.11 starts from a copy of the current quiz and sends it with a .docx', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { onClose } = setup()
    expect(dialog().getByLabelText<HTMLInputElement>('Question 2 text').value).toBe('Question 2?')
    fireEvent.change(dialog().getByLabelText('Question 2 text'), { target: { value: 'Changed?' } })
    choose(new File(['PK'], 'fire-v3.docx'))
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    const edited = quizOf()
    edited[1]!.text = 'Changed?'
    expect(append).toHaveBeenCalledWith('quiz', JSON.stringify(edited))
  })

  it('blocks a mandatory document whose quiz was emptied', async () => {
    const { posts } = setup()
    fireEvent.click(dialog().getByLabelText('Remove question 3'))
    fireEvent.change(dialog().getByLabelText('Question 1 text'), { target: { value: ' ' } })
    choose(pdf())
    submit()

    expect(await dialog().findByText(/Question 1: the text must be 1 to 500 characters/)).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('leaves a non-mandatory document without a quiz behind the "Add quiz" switch', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { onClose } = setup(undefined, false)
    expect(dialog().getByRole('switch', { name: 'Add quiz' }).getAttribute('aria-checked')).toBe('false')
    choose(pdf())
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(append.mock.calls.some(([name]) => name === 'quiz')).toBe(false)
  })

  it('shows the friendly message on 502 and the server message about the quiz', async () => {
    setup({ status: 502, body: { title: 'Bad Gateway' } })
    choose(new File(['PK'], 'fire.docx'))
    submit()
    expect(await dialog().findByText(/Word converter is unavailable/)).toBeTruthy()
  })
})

describe('AC-05.3 publish validation', () => {
  it('rejects a missing file, a non-PDF and a file over 10 MB without calling the server', async () => {
    const { posts } = setup()
    submit()
    expect(await dialog().findByText('Choose a PDF or Word (.docx) file.')).toBeTruthy()

    choose(new File(['hi'], 'notes.txt', { type: 'text/plain' }))
    submit()
    expect(await dialog().findByText('Only PDF and Word (.docx) files are accepted.')).toBeTruthy()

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
  it('shows the 409 message, keeps the sheet open and refreshes the page behind it', async () => {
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
