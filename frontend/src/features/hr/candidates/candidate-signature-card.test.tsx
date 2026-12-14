import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue('t')
})

const signature = {
  signedAt: '2026-12-08T01:05:00Z',
  signedAtNz: '8 December 2026 14:05 NZDT',
  ipAddress: '203.0.113.7',
  userAgent: 'TestBrowser/1.0',
  method: 'Typed' as const,
  typedName: 'Augusta Lovelace',
  unsignedSha256: 'a'.repeat(64),
  signedSha256: 'b'.repeat(64),
  signedDocumentId: 'doc-signed-1',
}

describe('the signature card', () => {
  it('AC-14.10 shows every signature detail and both hashes', async () => {
    serveDetail(detailOf({ status: 'ContractSigned', signature }))
    renderApp(`/candidates/${detailId}`)

    const card = await screen.findByRole('region', { name: 'Signature' })
    fireEvent.click(within(card).getByRole('button', { name: 'Show signature details' }))
    for (const text of ['8 December 2026 14:05 NZDT', '203.0.113.7', 'TestBrowser/1.0', 'Typed', 'Augusta Lovelace', 'a'.repeat(64), 'b'.repeat(64)]) {
      expect(card.textContent).toContain(text)
    }
    expect(card.textContent).toContain('(UTC)')
    expect(screen.getByRole('button', { name: 'Download signed agreement PDF' })).toBeTruthy()
  })

  it('AC-28.2 AC-28.5 masks the IP address and user agent until Show and masks them again on Hide', async () => {
    serveDetail(detailOf({ status: 'ContractSigned', signature }))
    renderApp(`/candidates/${detailId}`)

    const card = within(await screen.findByRole('region', { name: 'Signature' }))
    expect(card.getByText('203.0.•••.•••')).toBeTruthy()
    expect(card.getByText('TestBrowser/1.0 •••')).toBeTruthy()
    expect(card.queryByText('203.0.113.7')).toBeNull()
    fireEvent.click(card.getByRole('button', { name: 'Show signature details' }))
    expect(card.getByText('203.0.113.7')).toBeTruthy()
    expect(card.getByText('TestBrowser/1.0')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Hide signature details' }))
    expect(card.getByText('203.0.•••.•••')).toBeTruthy()
  })

  it('AC-14.10 downloads the sealed PDF through the admin document endpoint', async () => {
    const api = serveDetail(detailOf({ status: 'ContractSigned', signature }))
    renderApp(`/candidates/${detailId}`)
    Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:pdf'), revokeObjectURL: vi.fn() })
    const saved: string[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })

    fireEvent.click(await screen.findByRole('button', { name: 'Download signed agreement PDF' }))

    await vi.waitFor(() => expect(saved).toEqual(['Employment agreement (signed).pdf']))
    expect(api.calls.at(-1)!.path).toBe('/api/admin/documents/doc-signed-1/content')
  })

  it('AC-14.10 shows no card before signing', async () => {
    serveDetail(detailOf({ status: 'ContractReady' }))
    renderApp(`/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    expect(screen.queryByRole('region', { name: 'Signature' })).toBeNull()
  })

  it('AC-17.2 offers no activation for a ContractSigned candidate (the induction is still open)', async () => {
    serveDetail(detailOf({ status: 'ContractSigned' }))
    renderApp(`/candidates/${detailId}`)
    await screen.findByRole('heading', { name: 'Ada Lovelace' })

    expect(screen.queryByRole('button', { name: /Activate|Convert/ })).toBeNull()
  })
})
