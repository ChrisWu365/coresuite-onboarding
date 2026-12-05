import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId } from '@/test/employees'
import { contractOf, signedDocument } from './contract-fixtures'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})
afterEach(() => vi.restoreAllMocks())
import { openContracts as open, serveContractsPage as serve } from '@/test/contracts'

describe('AC-04.10 upload signed', () => {
  it('offers Upload signed only for Sent contracts, with the signed download once Signed', async () => {
    serve(() => ({
      status: 200,
      body: [
        contractOf({ id: 'a', title: 'A', status: 'ReadyToSend' }),
        contractOf({ id: 'b', title: 'B', status: 'Sent' }),
        contractOf({ id: 'c', title: 'C', status: 'Cancelled' }),
        contractOf({ id: 'd', title: 'D', status: 'Expired' }),
        contractOf({ id: 'e', title: 'E', status: 'Signed', signedDocument }),
      ],
    }))
    const section = await open()
    await section.findByRole('row', { name: /^A/ })
    expect(section.getAllByRole('button', { name: /^Upload signed / }).map((b) => b.getAttribute('aria-label'))).toEqual(['Upload signed B'])
    expect(section.getAllByRole('button', { name: /^Download signed PDF/ }).map((b) => b.getAttribute('aria-label'))).toEqual([
      'Download signed PDF of E',
    ])
  })

  it('uploads from the row, closes the dialog and shows the contract as signed', async () => {
    let contract = contractOf({ status: 'Sent', employeeId: detailId })
    const calls = serve(
      () => ({ status: 200, body: [contract] }),
      () => {
        contract = { ...contract, status: 'Signed', signedDocument }
        return { status: 200, body: contract }
      },
    )
    const section = await open()

    fireEvent.click(await section.findByRole('button', { name: 'Upload signed Employment agreement' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Upload signed contract' }))
    fireEvent.change(dialog.getByLabelText('Signed PDF file'), { target: { files: [new File(['%PDF-1.4'], 'signed.pdf')] } })
    fireEvent.click(dialog.getByRole('button', { name: 'Upload' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(await section.findByRole('button', { name: 'Download signed PDF of Employment agreement' })).toBeTruthy()
    expect(calls.find((c) => c.method === 'POST')?.path).toBe('/api/admin/contracts/c-1/signed')
    expect(section.queryByRole('button', { name: /^Upload signed / })).toBeNull()
  })
})
