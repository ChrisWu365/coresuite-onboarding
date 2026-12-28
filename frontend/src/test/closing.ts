import { fireEvent, screen, within } from '@testing-library/react'
import type { CandidateDetail, CandidateStatus } from '@/features/hr/candidates/candidates-api'
import { click } from './candidate-detail'
import { detailId, detailOf, serveDetail } from './candidates'
import { renderApp } from './render-app'

/** Signed late in the UTC day, so the New Zealand day of signing is the next one: 11 January 2020. */
export const signature: NonNullable<CandidateDetail['signature']> = {
  signedAt: '2020-01-10T23:30:00Z',
  signedAtNz: '11 January 2020 12:30 NZDT',
  ipAddressMasked: '203.0.•••',
  userAgentMasked: 'Mozilla/5.0 •••',
  method: 'Typed',
  typedName: 'Ada Lovelace',
  signedSha256: 'a'.repeat(64),
  unsignedSha256: 'b'.repeat(64),
  signedDocumentId: 'doc-signed',
}

export const induction: NonNullable<CandidateDetail['induction']> = {
  signedAt: '2020-01-12T01:00:00Z',
  signedAtNz: '12 January 2020 14:00 NZDT',
  ipAddressMasked: '203.0.•••',
  userAgentMasked: 'Mozilla/5.0 •••',
  method: 'Typed',
  typedName: 'Ada Lovelace',
  pdfSha256: 'c'.repeat(64),
  documentId: 'doc-acknowledgement',
}

/** Who has signed the agreement; past `ContractSigned` the H&S induction is signed too. */
export const signedDetail = (status: CandidateStatus = 'ContractSigned', over: Partial<CandidateDetail> = {}) =>
  detailOf({ status, signature, induction: status === 'ContractSigned' ? null : induction, ...over })

type Write = Parameters<typeof serveDetail>[1]

export async function openCloseDialog(detail: CandidateDetail = signedDetail(), write?: Write) {
  const api = serveDetail(detail, write)
  renderApp(`/app/candidates/${detailId}`)
  await screen.findByRole('heading', { name: 'Ada Lovelace' })
  click('Close candidate')
  const dialog = within(await screen.findByRole('dialog', { name: 'Close candidate' }))
  return { api, dialog }
}

type Dialog = Awaited<ReturnType<typeof openCloseDialog>>['dialog']

export const choose = (dialog: Dialog, outcome: string) => fireEvent.click(dialog.getByRole('radio', { name: outcome }))
export const fill = (dialog: Dialog, label: string, value: string) => fireEvent.change(dialog.getByLabelText(label), { target: { value } })
export const send = (dialog: Dialog) => fireEvent.click(dialog.getByRole('button', { name: 'Close candidate' }))
