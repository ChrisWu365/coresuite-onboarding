import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { PermissionKey } from '@/api/me-api'
import { getAccessToken } from '@/auth/userManager'
import { detailId as candidateId, detailOf, serveDetail } from '@/test/candidates'
import { openEmployee } from '@/test/employee-page'
import { mockApi, renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'
import { contractOf } from './contracts/contract-fixtures'
import { templateDetailOf } from './contract-templates/contract-template-fixtures'
import { hsDetailOf } from './hs-documents/hs-document-fixtures'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const file = (id: string, documentTypeId: number, originalFileName: string) => ({
  id,
  documentTypeId,
  documentTypeCode: 'x',
  originalFileName,
  sizeBytes: 2048,
  createdAt: '2026-12-02T00:00:00Z',
  updatedAt: '2026-12-02T00:00:00Z',
})
const passport = file('doc-1', 2, 'passport.pdf')
const agreementFile = file('doc-2', 3, 'agreement.pdf')
const signedFile = file('doc-3', 4, 'signed.pdf')

/** The system roles cannot hold one permission only, so a list of exactly the reads plus the named extras stands in for a custom role. */
const holding = (...extra: PermissionKey[]) => [...permissionsOf.Member, ...extra]

async function openCandidateDocuments() {
  serveDetail(detailOf({ documents: [passport, agreementFile, signedFile] }))
  renderApp(`/app/candidates/${candidateId}`)
  await screen.findByRole('heading', { name: 'Ada Lovelace' })
  return screen.getAllByRole('table').find((table) => table.textContent?.includes('passport.pdf'))!
}

describe('AC-31.12 downloads of a candidate document', () => {
  it('with sensitive_data.read and pay.read every file has Download', async () => {
    signInAs('Admin')
    const table = within(await openCandidateDocuments())

    expect(table.getAllByRole('button', { name: /^Download / })).toHaveLength(3)
    expect(table.queryByText('No access')).toBeNull()
  })

  it('with sensitive_data.read alone a personal file downloads, an agreement (types 3 and 4) says No access', async () => {
    signInAs('Admin', holding('candidates.manage', 'sensitive_data.read'))
    const table = within(await openCandidateDocuments())

    expect(table.getByRole('button', { name: 'Download passport.pdf' })).toBeTruthy()
    expect(table.queryByRole('button', { name: 'Download agreement.pdf' })).toBeNull()
    expect(table.queryByRole('button', { name: 'Download signed.pdf' })).toBeNull()
    expect(table.getAllByText('No access')).toHaveLength(2)
    expect(table.getByText('agreement.pdf')).toBeTruthy() // names, types and sizes stay visible
    expect(table.getByText('Employment contracts')).toBeTruthy()
  })

  it('with pay.read alone nothing downloads: every file needs sensitive_data.read', async () => {
    signInAs('Admin', holding('pay.read'))
    const table = within(await openCandidateDocuments())

    expect(table.queryByRole('button', { name: /^Download / })).toBeNull()
    expect(table.getAllByText('No access')).toHaveLength(3)
    expect(table.getAllByText('2.0 KB')).toHaveLength(3)
  })

  it('a Member sees no download but still the file names', async () => {
    signInAs('Member')
    const table = within(await openCandidateDocuments())

    expect(table.queryByRole('button', { name: /^Download / })).toBeNull()
    expect(table.getByText('passport.pdf')).toBeTruthy()
  })
})

describe('AC-31.12 the agreement, the signed agreement and the H&S acknowledgement of a candidate', () => {
  const detail = () =>
    detailOf({
      status: 'ContractSigned',
      agreement: { contractId: 'c-1', title: 'Standard agreement', status: 'Sent', generatedAt: '2026-12-03T01:00:00Z', document: agreementFile },
      signature: {
        signedAt: '2026-12-08T01:05:00Z',
        signedAtNz: '8 December 2026 14:05 NZDT',
        ipAddressMasked: '203.0.•••.•••',
        userAgentMasked: 'TestBrowser/1.0 •••',
        method: 'Typed',
        typedName: 'Augusta Lovelace',
        unsignedSha256: 'a'.repeat(64),
        signedSha256: 'b'.repeat(64),
        signedDocumentId: 'doc-signed-1',
      },
      induction: {
        signedAt: '2026-12-09T01:05:00Z',
        signedAtNz: '9 December 2026 14:05 NZDT',
        ipAddressMasked: '203.0.•••.•••',
        userAgentMasked: 'TestBrowser/1.0 •••',
        method: 'Typed',
        typedName: 'Augusta Lovelace',
        pdfSha256: 'c'.repeat(64),
        documentId: 'doc-induction-1',
      },
    })

  it('without pay.read the two agreement downloads say No access and the acknowledgement stays (it states no pay rate)', async () => {
    signInAs('Admin', holding('sensitive_data.read'))
    serveDetail(detail())
    renderApp(`/app/candidates/${candidateId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    expect(screen.queryByRole('button', { name: 'Download agreement PDF' })).toBeNull()
    expect(within(screen.getByRole('region', { name: 'Agreement' })).getByText('No access')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Download signed agreement PDF' })).toBeNull()
    expect(within(screen.getByRole('region', { name: 'Signature' })).getByText('No access')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download H&S acknowledgement PDF' })).toBeTruthy()
  })

  it('with both permissions all three download', async () => {
    signInAs('Admin')
    serveDetail(detail())
    renderApp(`/app/candidates/${candidateId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    expect(screen.getByRole('button', { name: 'Download agreement PDF' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download signed agreement PDF' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download H&S acknowledgement PDF' })).toBeTruthy()
  })
})

describe('AC-31.12 files of an employee and the PDFs of its contracts', () => {
  it('an employee file downloads with sensitive_data.read; its contract PDFs need pay.read too', async () => {
    signInAs('Admin', holding('sensitive_data.read'))
    await openEmployee({ documents: [passport] }, { contracts: [contractOf({ title: 'Employment agreement' })] })

    expect(await screen.findByRole('button', { name: 'Download passport.pdf' })).toBeTruthy()
    const contracts = within(screen.getByRole('region', { name: 'Contracts' }))
    expect(await contracts.findByText('No access')).toBeTruthy()
    expect(contracts.queryByRole('button', { name: /^Download unsigned PDF/ })).toBeNull()
    expect(contracts.getByText('Employment agreement')).toBeTruthy()
  })

  it('with both permissions the contract PDFs download', async () => {
    signInAs('Admin')
    await openEmployee({}, { contracts: [contractOf({ title: 'Employment agreement' })] })

    expect(await screen.findByRole('button', { name: 'Download unsigned PDF of Employment agreement' })).toBeTruthy()
  })

  it('a role with pay.read but not sensitive_data.read downloads neither', async () => {
    signInAs('Admin', holding('pay.read'))
    await openEmployee({ documents: [passport] }, { contracts: [contractOf({ title: 'Employment agreement' })] })

    expect(screen.queryByRole('button', { name: /^Download/ })).toBeNull()
    expect(await within(screen.getByRole('region', { name: 'Contracts' })).findByText('No access')).toBeTruthy()
  })
})

describe('AC-31.12 template and H&S version files need only their own read permission', () => {
  it('a contract template version downloads with contract_templates.read alone', async () => {
    signInAs('Admin', holding())
    mockApi(() => ({ status: 200, body: templateDetailOf() }))
    renderApp('/app/contracts/ct-1')

    expect(await screen.findByRole('button', { name: 'Download version 1' })).toBeTruthy()
  })

  it('an H&S version downloads with hs.read alone', async () => {
    signInAs('Admin', holding())
    mockApi(() => ({ status: 200, body: hsDetailOf() }))
    renderApp('/app/hs-documents/h-1')

    expect(await screen.findByRole('button', { name: 'Download version 1' })).toBeTruthy()
  })
})
