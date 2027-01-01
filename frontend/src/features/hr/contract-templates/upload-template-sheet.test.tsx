import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { contractTemplateDetailKey, contractTemplatesQueryKey } from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import { mockApi } from '@/test/render-app'
import * as saveBlob from '@/features/hr/shared/save-blob'
import { docx, templateOf } from './contract-template-fixtures'
import { UploadTemplateSheet } from './upload-template-sheet'

vi.mock('@/auth/userManager')

const createObjectURL = vi.fn(() => 'blob:preview')
const revokeObjectURL = vi.fn()

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  createObjectURL.mockClear()
  revokeObjectURL.mockClear()
  URL.createObjectURL = createObjectURL
  URL.revokeObjectURL = revokeObjectURL
})

afterEach(() => vi.restoreAllMocks())

type Reply = { status: number; body?: unknown }

function setup(reply: Reply = { status: 201, body: templateOf() }, templateId?: string) {
  const calls: { method: string; path: string; body: unknown }[] = []
  mockApi((method, url, body) => {
    calls.push({ method, path: url.pathname, body })
    return reply
  })
  const queryClient = new QueryClient()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={queryClient}>
      <UploadTemplateSheet templateId={templateId} nextVersion={3} onClose={onClose} />
    </QueryClientProvider>,
  )
  return { calls, invalidate, onClose }
}

const sheet = () => within(screen.getByRole('dialog', { name: /Upload/ }))
const choose = (file: File) => fireEvent.change(sheet().getByLabelText('Word file (.docx)'), { target: { files: [file] } })
const title = (value: string) => fireEvent.change(sheet().getByLabelText('Title'), { target: { value } })
const publish = () => fireEvent.click(sheet().getByRole('button', { name: 'Publish' }))
const preview = () => fireEvent.click(sheet().getByRole('button', { name: 'Preview' }))

describe('AC-12.1 create a template', () => {
  it('AC-12.1 posts title and file, refreshes the list and closes', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { calls, invalidate, onClose } = setup()
    const file = docx()
    title('  Agreement ')
    choose(file)
    publish()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(calls).toEqual([{ method: 'POST', path: '/api/admin/contract-templates', body: { title: 'Agreement', file: 'blob' } }])
    expect(append).toHaveBeenCalledWith('title', 'Agreement')
    expect(append).toHaveBeenCalledWith('file', file, 'agreement.docx')
    expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toContainEqual(contractTemplatesQueryKey)
  })

  it('AC-12.1 validates the title and the file before calling the server', async () => {
    const { calls } = setup()
    publish()
    expect(await sheet().findByText('Title is required.')).toBeTruthy()
    expect(sheet().getByText('Choose a .docx file.')).toBeTruthy()

    title('x'.repeat(201))
    choose(new File(['hi'], 'notes.pdf'))
    publish()
    expect(await sheet().findByText('Title must be 200 characters or fewer.')).toBeTruthy()
    expect(sheet().getByText('Only .docx files are accepted.')).toBeTruthy()

    title('ok')
    choose(docx('big.docx', 11 * 1024 * 1024))
    publish()
    expect(await sheet().findByText('The file must be 10 MB or smaller.')).toBeTruthy()
    expect(calls).toEqual([])
  })

  it('AC-12.1 shows a duplicate title (409) under the title field', async () => {
    setup({ status: 409, body: { title: 'Conflict', errors: { title: ['A template with this title already exists.'] } } })
    title('Agreement')
    choose(docx())
    publish()

    expect((await sheet().findByText('A template with this title already exists.')).closest('div')?.querySelector('#template-title')).toBeTruthy()
  })
})

describe('AC-12.4 to AC-12.8 server file errors', () => {
  it('AC-12.4 shows the tag and file errors of a 400 under the file field and keeps the sheet open', async () => {
    const { onClose } = setup({ status: 400, body: { title: 'Invalid', errors: { file: ['Unknown tag: {{legal_ful_name}}.'] } } })
    title('Agreement')
    choose(docx())
    publish()

    const message = await sheet().findByText('Unknown tag: {{legal_ful_name}}.')
    expect(message.closest('div')?.querySelector('#template-file')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
  })
})

describe('AC-12.2 publish a new version', () => {
  it('AC-12.2 has no title field, names the next version, posts the file and refreshes detail and list', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { calls, invalidate, onClose } = setup({ status: 200, body: templateOf() }, 'ct-1')
    expect(sheet().queryByLabelText('Title')).toBeNull()
    expect(sheet().getByText('Version 3')).toBeTruthy()
    const file = docx('v3.docx')
    choose(file)
    publish()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(calls).toEqual([{ method: 'POST', path: '/api/admin/contract-templates/ct-1/versions', body: { file: 'blob' } }])
    expect(append).toHaveBeenCalledWith('file', file, 'v3.docx')
    const keys = invalidate.mock.calls.map(([filters]) => filters?.queryKey)
    expect(keys).toContainEqual(contractTemplateDetailKey('ct-1'))
    expect(keys).toContainEqual(contractTemplatesQueryKey)
  })

  it('AC-12.13 shows the 409 of an inactive template on the form', async () => {
    setup({ status: 409, body: { title: 'Conflict', errors: { status: ['The template is inactive.'] } } }, 'ct-1')
    choose(docx())
    publish()

    expect((await screen.findByText('The template is inactive.')).getAttribute('role')).toBe('alert')
  })
})

describe('AC-24.2 the file field', () => {
  it('AC-24.2 states the type, the merge tags and the size, tied to the input', () => {
    setup(undefined, 't-1')
    const input = sheet().getByLabelText('Word file (.docx)')
    const hint = document.getElementById(input.getAttribute('aria-describedby') ?? '')
    expect(hint?.textContent).toBe('.docx with merge tags such as {{legal_full_name}}, up to 10 MB')
  })
})

describe('AC-12.9 preview', () => {
  it('AC-12.9 posts to the preview endpoint, shows the PDF in an iframe and revokes the blob URL on close', async () => {
    const append = vi.spyOn(FormData.prototype, 'append')
    const { calls, onClose } = setup({ status: 200, body: {} })
    const file = docx()
    choose(file)
    preview()

    const frame = await screen.findByTitle('Contract preview')
    expect(frame.getAttribute('src')).toBe('blob:preview')
    expect(screen.getByRole('dialog', { name: 'Preview', description: 'Sample data' })).toBeTruthy()
    expect(calls).toEqual([{ method: 'POST', path: '/api/admin/contract-templates/preview', body: { file: 'blob' } }])
    expect(append).toHaveBeenCalledWith('file', file, 'agreement.docx')

    fireEvent.click(within(screen.getByRole('dialog', { name: 'Preview' })).getByRole('button', { name: 'Close' }))
    await waitFor(() => expect(screen.queryByTitle('Contract preview')).toBeNull())
    expect(revokeObjectURL).toHaveBeenCalledWith('blob:preview')
    expect(onClose).not.toHaveBeenCalled()
  })

  it('AC-12.9 needs a valid file and does not call the server without one', async () => {
    const { calls } = setup()
    preview()

    expect(await sheet().findByText('Choose a .docx file.')).toBeTruthy()
    expect(calls).toEqual([])
  })

  it('AC-12.4 shows tag errors of a 400 under the file field', async () => {
    setup({ status: 400, body: { title: 'Invalid', errors: { file: ['Missing mandatory tag: {{hourly_rate}}.'] } } })
    choose(docx())
    preview()

    expect(await sheet().findByText('Missing mandatory tag: {{hourly_rate}}.')).toBeTruthy()
  })

  it('AC-12.9 revokes the blob URL when the sheet unmounts with the preview open', async () => {
    mockApi(() => ({ status: 200, body: {} }))
    const { unmount } = render(
      <QueryClientProvider client={new QueryClient()}>
        <UploadTemplateSheet onClose={vi.fn()} />
      </QueryClientProvider>,
    )
    choose(docx())
    preview()
    await screen.findByTitle('Contract preview')

    unmount()

    expect(revokeObjectURL).toHaveBeenCalledWith('blob:preview')
  })

  it('AC-12.10 shows the converter message of a 502 on the form', async () => {
    setup({ status: 502, body: { title: 'Bad gateway', detail: 'The PDF converter is unavailable. Try again later.' } })
    choose(docx())
    preview()

    expect((await sheet().findByText('The PDF converter is unavailable. Try again later.')).getAttribute('role')).toBe('alert')
  })
})

describe('AC-20.5 and AC-20.7 sample template in the dialog', () => {
  it('AC-20.5 offers the sample download when creating and calls the sample endpoint', async () => {
    vi.spyOn(saveBlob, 'saveBlob').mockImplementation(() => undefined)
    const { calls } = setup({ status: 200, body: {} })

    fireEvent.click(sheet().getByRole('button', { name: 'Download sample template' }))

    await waitFor(() => expect(calls).toEqual([{ method: 'GET', path: '/api/admin/contract-templates/sample', body: undefined }]))
  })

  it('AC-20.7 shows the sample-wording refusal (400) under the file field and keeps the sheet open', async () => {
    const { onClose } = setup({
      status: 400,
      body: { title: 'Invalid', errors: { file: ['The file still contains the sample wording. Replace it with your own reviewed wording.'] } },
    })
    title('Agreement')
    choose(docx())
    publish()

    const message = await sheet().findByText(/still contains the sample wording/)
    expect(message.closest('div')?.querySelector('#template-file')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
  })
})

describe('AC-24.3 file field in the upload sheet', () => {
  it('AC-24.3 shows the chosen file as a row with Replace and Remove, and Remove empties the field', async () => {
    setup()
    choose(docx('agreement.docx'))

    expect(await sheet().findByText('agreement.docx')).toBeTruthy()
    expect(sheet().getByRole('button', { name: 'Replace' })).toBeTruthy()
    fireEvent.click(sheet().getByRole('button', { name: 'Remove' }))

    await waitFor(() => expect(sheet().queryByText('agreement.docx')).toBeNull())
  })

  it('AC-24.3 shows the file error under the drop zone', async () => {
    setup()
    title('Agreement')
    publish()

    expect(await sheet().findByText('Choose a .docx file.')).toBeTruthy()
  })
})
