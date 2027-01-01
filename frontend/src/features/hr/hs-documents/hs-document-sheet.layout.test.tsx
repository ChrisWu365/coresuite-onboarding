import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { fillQuiz } from '@/test/hs-quiz'
import { mockApi } from '@/test/render-app'
import { hsDocumentOf } from './hs-document-fixtures'
import { HsDocumentSheet } from './hs-document-sheet'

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
      <HsDocumentSheet mode="upload" onClose={onClose} />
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

describe('AC-24.6 upload sheet', () => {
  it('AC-24.6 groups the fields in a Document section with the sample download and a Required quiz for a mandatory document', () => {
    setup()
    expect(dialog().getByRole('group', { name: 'Document' })).toBeTruthy()
    expect(dialog().getByRole('button', { name: 'Download sample document' })).toBeTruthy()
    expect(dialog().getByText('Required, 3 to 5 questions')).toBeTruthy()
    expect(dialog().queryByRole('switch', { name: 'Add quiz' })).toBeNull()
  })

  it('AC-24.6 counts the questions, disables Remove option at 2 options and Add question at 5', () => {
    setup()
    expect(dialog().getByText('3 of 5 questions')).toBeTruthy()
    expect(dialog().getByRole<HTMLButtonElement>('button', { name: 'Remove question 1 option 1' }).disabled).toBe(true)
    fireEvent.click(dialog().getByRole('button', { name: 'Add option to question 1' }))
    expect(dialog().getByRole<HTMLButtonElement>('button', { name: 'Remove question 1 option 1' }).disabled).toBe(false)
    fireEvent.click(dialog().getByRole('button', { name: 'Add question' }))
    fireEvent.click(dialog().getByRole('button', { name: 'Add question' }))
    expect(dialog().getByText('5 of 5 questions')).toBeTruthy()
    expect(dialog().getByRole<HTMLButtonElement>('button', { name: 'Add question' }).disabled).toBe(true)
  })

  it('AC-24.6 shows the Add quiz switch off by default for an optional document and reveals the editor when it is turned on', () => {
    setup()
    fireEvent.click(dialog().getByLabelText('Mandatory: employees must acknowledge it'))
    expect(dialog().getByRole('switch', { name: 'Add quiz' }).getAttribute('aria-checked')).toBe('false')
    expect(dialog().queryByLabelText('Question 1 text')).toBeNull()
    fireEvent.click(dialog().getByRole('switch', { name: 'Add quiz' }))
    expect(dialog().getByLabelText('Question 1 text')).toBeTruthy()
  })

  it('AC-24.6 cannot be closed with Escape while saving', async () => {
    let release: () => void = () => undefined
    vi.mocked(fetch).mockImplementation(() => new Promise<Response>((resolve) => (release = () => resolve(new Response(JSON.stringify(hsDocumentOf()), { status: 201, headers: { 'Content-Type': 'application/json' } })))))
    const onClose = vi.fn()
    render(
      <QueryClientProvider client={new QueryClient()}>
        <HsDocumentSheet mode="upload" onClose={onClose} />
      </QueryClientProvider>,
    )
    title('Fire safety')
    choose(pdf())
    fillQuiz(dialog())
    submit()

    await waitFor(() => expect(dialog().getByRole('button', { name: 'Uploading…' })).toBeTruthy())
    expect(dialog().getByRole('status').textContent).toContain('Saving…')
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    expect(onClose).not.toHaveBeenCalled()
    release()
    await waitFor(() => expect(onClose).toHaveBeenCalled())
  })
})
