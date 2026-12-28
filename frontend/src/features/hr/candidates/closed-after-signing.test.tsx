import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { signature, signedDetail } from '@/test/closing'
import { renderApp } from '@/test/render-app'
import type { CandidateDetail } from './candidates-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Closing = NonNullable<CandidateDetail['closing']>
const closing = (over: Partial<Closing>): Closing => ({ outcome: 'Withdrew', withdrewOn: null, withdrewBy: null, condition: null, ...over })

async function show(detail: CandidateDetail, write?: Parameters<typeof serveDetail>[1]) {
  const api = serveDetail(detail, write)
  renderApp(`/app/candidates/${detailId}`)
  await screen.findByRole('heading', { name: 'Ada Lovelace' })
  return api
}

describe('a candidate closed after signing', () => {
  it.each<[Partial<Closing>, string | null, string]>([
    [{ withdrewOn: '2027-01-05', withdrewBy: 'Phone' }, null, 'The candidate withdrew. They told HR on 5 Jan 2027 by phone.'],
    [{ withdrewOn: '2027-01-05', withdrewBy: 'InPerson' }, 'Moving away.', 'The candidate withdrew. They told HR on 5 Jan 2027 in person. Note: Moving away.'],
    [{ outcome: 'ConditionNotMet', condition: 'RightToWork' }, null, 'A condition of the offer was not met: right to work.'],
    [{ outcome: 'ConditionNotMet', condition: 'HsInduction' }, null, 'A condition of the offer was not met: H&S induction not completed.'],
    [{ outcome: 'ConditionNotMet', condition: 'Other' }, 'Forklift licence', 'A condition of the offer was not met: another condition in the agreement. Note: Forklift licence'],
    [{ outcome: 'EnteredInError' }, 'Twice.', 'Entered in error or duplicate. Note: Twice.'],
  ])('AC-46.12 shows the outcome %o', async (over, note, text) => {
    await show(signedDetail('Closed', { closing: closing(over), reviewNote: note }))

    expect(screen.getByText(text)).toBeTruthy()
    expect(screen.queryByText(/^Reason:/)).toBeNull()
  })

  it('AC-49.7 keeps the reason of a closing before signing', async () => {
    await show(detailOf({ status: 'Closed', reviewNote: 'Took another job.' }))

    expect(screen.getByText('Reason: Took another job.')).toBeTruthy()
  })

  it('AC-46.12 shows the history sentence and still offers the signed documents', async () => {
    const document = { id: 'doc-agreement', documentTypeId: 6, documentTypeCode: 'EmploymentContracts', originalFileName: 'agreement.pdf', sizeBytes: 100, createdAt: signature.signedAt, updatedAt: signature.signedAt }
    await show(
      signedDetail('Closed', {
        closing: closing({ outcome: 'EnteredInError' }),
        reviewNote: 'Twice.',
        history: [{ action: 'Closed', reason: 'Entered in error or duplicate. Note: Twice.', occurredAt: '2027-01-05T00:00:00Z' } as CandidateDetail['history'][number]],
        agreement: { contractId: 'c-1', title: 'Standard agreement', status: 'Signed', generatedAt: signature.signedAt, document },
        induction: {
          signedAt: signature.signedAt,
          signedAtNz: signature.signedAtNz,
          ipAddressMasked: null,
          userAgentMasked: 'Mozilla/5.0 •••',
          method: 'Typed',
          typedName: 'Ada Lovelace',
          pdfSha256: 'c'.repeat(64),
          documentId: 'doc-ack',
        },
      }),
    )

    expect(within(screen.getByRole('list', { name: 'History' })).getByText('Reason: Entered in error or duplicate. Note: Twice.')).toBeTruthy()
    for (const name of ['Download agreement PDF', 'Download signed agreement PDF', 'Download H&S acknowledgement PDF']) {
      expect(screen.getByRole('button', { name })).toBeTruthy()
    }
  })

  it('AC-49.9 keeps the upload and shows why a signed document is not replaced', async () => {
    await show(signedDetail('Closed', { closing: closing({ outcome: 'EnteredInError' }), reviewNote: 'Twice.' }), () => ({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['A signed agreement cannot be replaced.'] } },
    }))
    fireEvent.change(screen.getByLabelText('PDF file'), { target: { files: [new File(['%PDF-'], 'a.pdf', { type: 'application/pdf' })] } })
    fireEvent.click(screen.getByRole('button', { name: 'Upload' }))

    expect((await screen.findByRole('alert')).textContent).toBe('A signed agreement cannot be replaced.')
  })
})
