import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { employeeDetailKey } from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import { mockApi } from '@/test/render-app'
import { contractOf, signedDocument } from './contract-fixtures'
import { contractsKey } from './contracts-api'
import { SignContractDialog } from './sign-contract-dialog'

vi.mock('@/auth/userManager')

afterEach(() => vi.restoreAllMocks())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

function setup(reply: Reply = { status: 200, body: contractOf({ status: 'Signed', signedDocument }) }) {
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
      <SignContractDialog contract={contractOf({ status: 'Sent' })} onClose={onClose} />
    </QueryClientProvider>,
  )
  return { posts, invalidate, onClose }
}

const dialog = () => within(screen.getByRole('dialog', { name: 'Upload signed contract' }))
const choose = (file: File) => fireEvent.change(dialog().getByLabelText('Signed PDF file'), { target: { files: [file] } })
const submit = () => fireEvent.click(dialog().getByRole('button', { name: 'Upload' }))
const pdf = () => new File(['%PDF-1.4'], 'signed.pdf', { type: 'application/pdf' })

describe('AC-04.10 signed upload dialog', () => {
  it('uploads the PDF, refreshes the contracts and the employee, and closes', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { posts, invalidate, onClose } = setup()
    const file = pdf()
    choose(file)
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts).toEqual(['/api/admin/contracts/c-1/signed'])
    expect(append).toHaveBeenCalledWith('file', file, 'signed.pdf')
    const keys = invalidate.mock.calls.map(([filters]) => filters?.queryKey)
    expect(keys).toContainEqual(contractsKey('e-1'))
    expect(keys).toContainEqual(employeeDetailKey('e-1'))
  })

  it('rejects a missing file and a non-PDF without calling the server', async () => {
    const { posts } = setup()
    submit()
    expect(await dialog().findByText('Choose a PDF file.')).toBeTruthy()

    choose(new File(['hi'], 'notes.txt', { type: 'text/plain' }))
    submit()
    expect(await dialog().findByText('Only PDF files are accepted.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('puts a server 400 on the file field and stays open', async () => {
    const { onClose } = setup({ status: 400, body: { title: 'Bad', errors: { file: ['The file is not a PDF.'] } } })
    choose(pdf())
    submit()

    expect(await dialog().findByText('The file is not a PDF.')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
  })
})

describe('AC-04.15 signed upload conflicts', () => {
  it('shows the 409 message at form level and refreshes the list', async () => {
    const { invalidate, onClose } = setup({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['The contract has expired.'] } },
    })
    choose(pdf())
    submit()

    expect(await dialog().findByText('The contract has expired.')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
    await waitFor(() => expect(invalidate).toHaveBeenCalled())
  })
})
