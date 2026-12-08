import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { hsDocumentsQueryKey } from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import { fillQuiz } from '@/test/hs-quiz'
import { mockApi } from '@/test/render-app'
import { hsDocumentOf, quizOf } from './hs-document-fixtures'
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
  const queryClient = new QueryClient()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={queryClient}>
      <UploadHsDocumentDialog onClose={onClose} />
    </QueryClientProvider>,
  )
  return { posts, invalidate, onClose }
}

const dialog = () => within(screen.getByRole('dialog', { name: 'Upload H&S document' }))
const title = (value: string) => fireEvent.change(dialog().getByLabelText('Title'), { target: { value } })
const choose = (file: File) => fireEvent.change(dialog().getByLabelText('File (PDF or Word)'), { target: { files: [file] } })
const submit = () => fireEvent.click(dialog().getByRole('button', { name: 'Upload' }))
const pdf = (name = 'fire.pdf', size = 1024) => {
  const file = new File(['%PDF-1.4'], name, { type: 'application/pdf' })
  Object.defineProperty(file, 'size', { value: size })
  return file
}

describe('AC-05.1 upload an H&S document', () => {
  it('uploads title, description, mandatory flag and PDF, refreshes the list and closes', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { posts, invalidate, onClose } = setup()
    const file = pdf()
    title('Fire safety')
    fireEvent.change(dialog().getByLabelText('Description (optional)'), { target: { value: 'Drills' } })
    fireEvent.click(dialog().getByLabelText('Mandatory: employees must acknowledge it'))
    choose(file)
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts.map((p) => p.path)).toEqual(['/api/admin/hs-documents'])
    expect(append).toHaveBeenCalledWith('title', 'Fire safety')
    expect(append).toHaveBeenCalledWith('description', 'Drills')
    expect(append).toHaveBeenCalledWith('isMandatory', 'false')
    expect(append).toHaveBeenCalledWith('file', file, 'fire.pdf')
    expect(append.mock.calls.some(([name]) => name === 'quiz')).toBe(false)
    expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toContainEqual(hsDocumentsQueryKey)
  })

  it('defaults to mandatory and accepts a 200 character title', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { onClose } = setup()
    title('x'.repeat(200))
    choose(pdf())
    fillQuiz(dialog())
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(append).toHaveBeenCalledWith('isMandatory', 'true')
  })
})

const docx = (name = 'fire.docx') => new File(['PK'], name)

describe('AC-15.1 upload a Word document with a quiz', () => {
  it('AC-15.11 accepts a .docx and sends the quiz as a JSON array, trimmed', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { posts, onClose } = setup()
    const file = docx()
    title('Fire safety')
    choose(file)
    fillQuiz(dialog())
    fireEvent.change(dialog().getByLabelText('Question 1 text'), { target: { value: '  Question 1?  ' } })
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts).toHaveLength(1)
    expect(append).toHaveBeenCalledWith('file', file, 'fire.docx')
    expect(append).toHaveBeenCalledWith('quiz', JSON.stringify(quizOf()))
  })

  it('shows a friendly message when the Word converter fails (502)', async () => {
    const { onClose } = setup({ status: 502, body: { title: 'Bad Gateway', detail: 'raw converter text' } })
    title('Fire safety')
    choose(docx())
    fillQuiz(dialog())
    submit()

    expect(await dialog().findByText(/Word converter is unavailable/)).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
  })
})

describe('AC-15.7 quiz is required for a mandatory document only', () => {
  it('AC-15.11 blocks a mandatory document without a valid quiz', async () => {
    const { posts } = setup()
    title('Fire safety')
    choose(pdf())
    submit()

    expect(await dialog().findByText('Question 1: the text must be 1 to 500 characters.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('offers an "Add quiz" switch for a non-mandatory document and sends no quiz while it is off', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { onClose } = setup()
    expect(dialog().queryByLabelText('Add quiz')).toBeNull()
    fireEvent.click(dialog().getByLabelText('Mandatory: employees must acknowledge it'))
    expect(dialog().queryByLabelText('Question 1 text')).toBeNull()
    title('Fire safety')
    choose(pdf())
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(append.mock.calls.some(([name]) => name === 'quiz')).toBe(false)
  })

  it('sends the quiz of a non-mandatory document once "Add quiz" is on', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { onClose } = setup()
    fireEvent.click(dialog().getByLabelText('Mandatory: employees must acknowledge it'))
    fireEvent.click(dialog().getByRole('switch', { name: 'Add quiz' }))
    fillQuiz(dialog())
    title('Fire safety')
    choose(pdf())
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(append).toHaveBeenCalledWith('quiz', JSON.stringify(quizOf()))
  })

  it('shows the server message about the quiz under the editor', async () => {
    const { onClose } = setup({ status: 400, body: { title: 'Bad', errors: { quiz: ['Question 2: mark one correct option.'] } } })
    title('Fire safety')
    choose(pdf())
    fillQuiz(dialog())
    submit()

    expect(await dialog().findByText('Question 2: mark one correct option.')).toBeTruthy()
    expect(dialog().queryByText('The action failed. Please try again.')).toBeNull()
    expect(onClose).not.toHaveBeenCalled()
  })
})

describe('AC-05.3 upload validation', () => {
  it('rejects a blank title and a missing file without calling the server', async () => {
    const { posts } = setup()
    title('   ')
    submit()

    expect(await dialog().findByText('Title is required.')).toBeTruthy()
    expect(dialog().getByText('Choose a PDF or Word (.docx) file.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('rejects a title over 200 and a description over 2000 characters', async () => {
    const { posts } = setup()
    title('x'.repeat(201))
    fireEvent.change(dialog().getByLabelText('Description (optional)'), { target: { value: 'y'.repeat(2001) } })
    choose(pdf())
    submit()

    expect(await dialog().findByText('Title must be 200 characters or fewer.')).toBeTruthy()
    expect(dialog().getByText('Description must be 2000 characters or fewer.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('rejects a non-PDF and a file over 10 MB', async () => {
    const { posts } = setup()
    title('Fire safety')
    choose(new File(['hi'], 'notes.txt', { type: 'text/plain' }))
    submit()
    expect(await dialog().findByText('Only PDF and Word (.docx) files are accepted.')).toBeTruthy()

    choose(pdf('big.pdf', 10 * 1024 * 1024 + 1))
    submit()
    expect(await dialog().findByText('The file must be 10 MB or smaller.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('puts the server field errors of a 400 on each field and keeps the dialog open', async () => {
    const { onClose } = setup({
      status: 400,
      body: {
        title: 'Bad',
        errors: {
          title: ['Title is taken.'],
          description: ['Description is bad.'],
          isMandatory: ['Mandatory is bad.'],
          file: ['The file is not a PDF.'],
        },
      },
    })
    title('Fire safety')
    choose(pdf())
    fillQuiz(dialog())
    submit()

    expect(await dialog().findByText('Title is taken.')).toBeTruthy()
    expect(dialog().getByText('Description is bad.')).toBeTruthy()
    expect(dialog().getByText('Mandatory is bad.')).toBeTruthy()
    expect(dialog().getByText('The file is not a PDF.')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
  })

  it('shows a generic message on an unexpected server failure', async () => {
    setup({ status: 500, body: { title: 'Boom' } })
    title('Fire safety')
    choose(pdf())
    fillQuiz(dialog())
    submit()

    expect(await dialog().findByText('The action failed. Please try again.')).toBeTruthy()
  })
})

describe('upload dialog actions', () => {
  it('closes on Cancel', () => {
    const { onClose } = setup()

    fireEvent.click(dialog().getByRole('button', { name: 'Cancel' }))

    expect(onClose).toHaveBeenCalled()
  })
})
