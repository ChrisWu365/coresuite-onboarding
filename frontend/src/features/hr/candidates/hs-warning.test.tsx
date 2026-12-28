import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { openNewCandidate, retiredTemplate, standardTemplate } from '@/test/candidates'
import { emptyBody } from '@/test/paged'
import { mockApi, renderApp } from '@/test/render-app'
import { signInAs, permissionsOf } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const warning = 'No mandatory H&S document is active'

function serve(setup: () => { status: number; body?: unknown }, templates = [standardTemplate]) {
  mockApi((_, url) => {
    if (url.pathname === '/api/admin/dashboard/setup') return setup()
    return { status: 200, body: url.pathname === '/api/admin/contract-templates' ? templates : emptyBody(url.pathname) }
  })
  renderApp('/app/candidates')
}
const answer = (mandatoryHsDocument: boolean) => () => ({ status: 200, body: { contractTemplate: true, mandatoryHsDocument, site: true, firstCandidate: false } })

describe('the H&S warning of a new candidate', () => {
  it('AC-48.6 warns without blocking and links to the H&S documents for hs.manage', async () => {
    serve(answer(false))
    const sheet = await openNewCandidate()

    expect(await sheet.findByText(warning)).toBeTruthy()
    expect(sheet.getByRole('link', { name: 'Go to H&S documents' })).toBeTruthy()
    expect(sheet.getByRole<HTMLButtonElement>('button', { name: 'Create candidate' }).disabled).toBe(false)
  })

  it('AC-48.6 shows the warning without the link to a member without hs.manage', async () => {
    signInAs('Admin', permissionsOf.Admin.filter((key) => key !== 'hs.manage'))
    serve(answer(false))
    const sheet = await openNewCandidate()

    expect(await sheet.findByText(warning)).toBeTruthy()
    expect(sheet.queryByRole('link', { name: 'Go to H&S documents' })).toBeNull()
  })

  it('AC-48.7 reads again each time the form opens and never shows the old answer meanwhile', async () => {
    let mandatory = false
    serve(() => answer(mandatory)())
    const first = await openNewCandidate()
    expect(await first.findByText(warning)).toBeTruthy()
    fireEvent.click(first.getByRole('button', { name: 'Cancel' }))

    mandatory = true
    const sheet = await openNewCandidate()
    expect(sheet.queryByText(warning)).toBeNull()
    expect(sheet.getByText(/Checking the H&S documents/)).toBeTruthy()
    await vi.waitFor(() => expect(sheet.queryByText(/Checking the H&S documents/)).toBeNull())
    expect(sheet.queryByText(warning)).toBeNull()
  })

  it('AC-48.7 puts the missing contract template above the warning', async () => {
    serve(answer(false), [retiredTemplate])
    const sheet = await openNewCandidate()

    const error = await sheet.findByText(/There is no active contract template/)
    const warned = await sheet.findByText(warning)
    expect(error.compareDocumentPosition(warned) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('AC-48.8 says it could not check, and Retry reads again', async () => {
    let fail = true
    serve(() => (fail ? { status: 500 } : answer(false)()))
    const sheet = await openNewCandidate()
    expect(await sheet.findByText('Could not check the H&S documents')).toBeTruthy()

    fail = false
    fireEvent.click(sheet.getByRole('button', { name: 'Retry' }))
    expect(await sheet.findByText(warning)).toBeTruthy()
    expect(screen.getByRole('dialog', { name: 'New candidate' })).toBeTruthy()
  })
})
