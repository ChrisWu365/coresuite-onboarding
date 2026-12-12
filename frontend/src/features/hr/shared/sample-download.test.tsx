import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi } from '@/test/render-app'
import { SampleDownload } from './sample-download'
import * as saveBlob from './save-blob'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

afterEach(() => vi.restoreAllMocks())

describe('AC-20.5 and AC-20.8 sample download', () => {
  it.each([
    ['contract-template', 'Download sample template', '/api/admin/contract-templates/sample', 'contract-template-sample.docx'],
    ['hs-document', 'Download sample document', '/api/admin/hs-documents/sample', 'hs-document-sample.docx'],
  ] as const)('AC-20.5 AC-20.8 %s: calls its endpoint and saves the file under its name', async (kind, label, path, fileName) => {
    const save = vi.spyOn(saveBlob, 'saveBlob').mockImplementation(() => undefined)
    const paths: string[] = []
    mockApi((_method, url) => {
      paths.push(`${_method} ${url.pathname}`)
      return { status: 200, body: {} }
    })
    render(<SampleDownload kind={kind} />)

    expect(screen.getByText(/Replace it with your own reviewed wording before you upload/)).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: label }))

    await waitFor(() => expect(save).toHaveBeenCalledWith(expect.any(Blob), fileName))
    expect(paths).toEqual([`GET ${path}`])
  })

  it.each([
    ['contract-template', 'Download sample template', 'contract-template-sample.docx'],
    ['hs-document', 'Download sample document', 'hs-document-sample.docx'],
  ] as const)('AC-20.5 AC-20.8 %s: shows an error when the download fails', async (kind, label, fileName) => {
    const save = vi.spyOn(saveBlob, 'saveBlob').mockImplementation(() => undefined)
    mockApi(() => ({ status: 500, body: { title: 'Boom' } }))
    render(<SampleDownload kind={kind} />)

    fireEvent.click(screen.getByRole('button', { name: label }))

    expect((await screen.findByRole('alert')).textContent).toBe(`Could not download ${fileName}. Please try again.`)
    expect(save).not.toHaveBeenCalled()
  })

  it('AC-20.10 shows an error when the server refuses the download (403)', async () => {
    mockApi(() => ({ status: 403 }))
    render(<SampleDownload kind="hs-document" />)

    fireEvent.click(screen.getByRole('button', { name: 'Download sample document' }))

    expect((await screen.findByRole('alert')).textContent).toContain('Could not download hs-document-sample.docx')
  })
})
