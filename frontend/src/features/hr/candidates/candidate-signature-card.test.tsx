import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'
import { fullEvidence, shows } from '@/test/sensitive'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue('t')
})

const signature = {
  signedAt: '2026-12-08T01:05:00Z',
  signedAtNz: '8 December 2026 14:05 NZDT',
  ipAddressMasked: '203.0.•••.•••',
  userAgentMasked: 'TestBrowser/1.0 •••',
  method: 'Typed' as const,
  typedName: 'Augusta Lovelace',
  unsignedSha256: 'a'.repeat(64),
  signedSha256: 'b'.repeat(64),
  signedDocumentId: 'doc-signed-1',
}

describe('the signature card', () => {
  it('AC-14.10 shows every signature detail and both hashes', async () => {
    serveDetail(detailOf({ status: 'ContractSigned', signature }))
    renderApp(`/app/candidates/${detailId}`)

    const card = await screen.findByRole('region', { name: 'Signature' })
    fireEvent.click(within(card).getByRole('button', { name: 'Show signature details' }))
    await within(card).findByText(fullEvidence.ipAddress!)
    for (const text of ['8 December 2026 14:05 NZDT', fullEvidence.ipAddress!, fullEvidence.userAgent!, 'Typed', 'Augusta Lovelace', 'a'.repeat(64), 'b'.repeat(64)]) {
      expect(card.textContent).toContain(text)
    }
    expect(card.textContent).toContain('(UTC)')
    expect(screen.getByRole('button', { name: 'Download signed agreement PDF' })).toBeTruthy()
  })

  it('AC-41.1 AC-41.2 masks the IP address and user agent until Show, asks the server, and masks them again on Hide', async () => {
    serveDetail(detailOf({ status: 'ContractSigned', signature }))
    renderApp(`/app/candidates/${detailId}`)

    const card = within(await screen.findByRole('region', { name: 'Signature' }))
    expect(card.getByText('203.0.•••.•••')).toBeTruthy()
    expect(card.getByText('TestBrowser/1.0 •••')).toBeTruthy()
    expect(card.queryByText(fullEvidence.ipAddress!)).toBeNull()
    fireEvent.click(card.getByRole('button', { name: 'Show signature details' }))
    expect(await card.findByText(fullEvidence.ipAddress!)).toBeTruthy()
    expect(card.getByText(fullEvidence.userAgent!)).toBeTruthy()
    expect(shows.calls).toEqual(['Signature'])
    fireEvent.click(card.getByRole('button', { name: 'Hide signature details' }))
    expect(card.getByText('203.0.•••.•••')).toBeTruthy()
  })

  it('AC-14.10 downloads the sealed PDF through the admin document endpoint', async () => {
    const api = serveDetail(detailOf({ status: 'ContractSigned', signature }))
    renderApp(`/app/candidates/${detailId}`)
    Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:pdf'), revokeObjectURL: vi.fn() })
    const saved: string[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })

    fireEvent.click(await screen.findByRole('button', { name: 'Download signed agreement PDF' }))

    await vi.waitFor(() => expect(saved).toEqual(['Employment agreement (signed).pdf']))
    expect(api.calls.some((call) => call.path === '/api/admin/documents/doc-signed-1/content')).toBe(true)
  })

  it('AC-14.10 shows no card before signing', async () => {
    serveDetail(detailOf({ status: 'ContractReady' }))
    renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    expect(screen.queryByRole('region', { name: 'Signature' })).toBeNull()
  })

  it('AC-17.2 offers no activation for a ContractSigned candidate (the induction is still open)', async () => {
    serveDetail(detailOf({ status: 'ContractSigned' }))
    renderApp(`/app/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    expect(screen.queryByRole('button', { name: /Activate|Convert/ })).toBeNull()
  })
})
