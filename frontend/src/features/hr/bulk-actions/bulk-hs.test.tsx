import { fireEvent, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { dialog, openAction, press, result, serveBulk } from '@/test/bulk-actions'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const open = async (action: string, server = serveBulk()) => {
  renderApp('/app/employees')
  await openAction(action)
  return server
}
const box = (name: RegExp) => dialog().findByRole('checkbox', { name })

describe('assigning H&S documents to many people', () => {
  it('AC-53.16 offers the active documents and asks for one', async () => {
    const server = await open('Assign H&S documents')
    await box(/Site safety rules/)

    expect(dialog().queryByRole('checkbox', { name: /Old rules/ })).toBeNull()
    expect(dialog().getByText('New workers get it')).toBeTruthy()
    press('Check')
    expect((await dialog().findByRole('alert')).textContent).toBe('Choose at least one document.')
    expect(server.posts).toHaveLength(0)
  })

  it('AC-53.16 AC-53.17 gives the number of emails, then assigns', async () => {
    const server = serveBulk()
    server.post = () => ({ status: 200, body: result(2, [['Ana', 'AlreadyAssigned'], ['Bo', 'NotEligible']], 1) })
    await open('Assign H&S documents', server)
    fireEvent.click(await box(/Site safety rules/))
    fireEvent.click(await box(/Working at height/))
    press('Check')

    expect(await dialog().findByText('2 people will get 2 documents they do not have yet.')).toBeTruthy()
    expect(dialog().getByText('1 person gets one email with a link.')).toBeTruthy()
    expect(dialog().getByText('Already has them')).toBeTruthy()
    expect(dialog().getByText('Offboarding or left')).toBeTruthy()
    press('Assign to 2 people')
    expect(await dialog().findByText('2 people assigned.')).toBeTruthy()
    expect(server.posts.at(-1)).toEqual({
      path: '/api/admin/employees/bulk/hs-documents',
      body: { employeeIds: server.employees.map((e) => e.id), hsDocumentIds: ['h-1', 'h-2'], validateOnly: false },
    })
  })

  it('AC-53.16 goes back to the form when a document was deactivated', async () => {
    const server = serveBulk()
    server.post = () => ({ status: 409, body: { title: 'Conflict', errors: { status: ['The document is not active.'] } } })
    await open('Assign H&S documents', server)
    fireEvent.click(await box(/Site safety rules/))
    press('Check')

    expect((await dialog().findByRole('alert')).textContent).toContain('The document is not active.')
    await waitFor(() => expect(server.gets.filter((path) => path === '/api/admin/hs-documents').length).toBeGreaterThan(1))
  })

  it('AC-53.16 covers failed and empty documents', async () => {
    const server = serveBulk()
    server.documentsReply = { status: 500 }
    await open('Assign H&S documents', server)

    expect((await dialog().findByRole('alert')).textContent).toBe('Could not load the H&S documents.')
    server.documentsReply = { status: 200, body: [] }
    press('Retry')
    expect(await dialog().findByText('No active H&S documents. Add or reactivate one first.')).toBeTruthy()
    expect(dialog().queryByRole('button', { name: 'Check' })).toBeNull()
  })
})

describe('emailing H&S links to many people', () => {
  it('AC-53.18 opens at the check, says that earlier links stop working, and sends', async () => {
    const server = serveBulk()
    server.post = () => ({ status: 200, body: result(2, [['Ana', 'EmailWaiting'], ['Bo', 'LinkRecent']]) })
    await open('Email H&S links', server)

    expect(await dialog().findByText('2 people will get an email with a new link.')).toBeTruthy()
    expect(dialog().getByText(/Their earlier links stop working\. If someone needs a link sooner, copy one on their own page\./)).toBeTruthy()
    expect(dialog().getByText('An email is already waiting')).toBeTruthy()
    expect(dialog().getByText('Got a link in the last 24 hours')).toBeTruthy()
    expect(dialog().queryByText(/following days/)).toBeNull()
    expect(dialog().queryByRole('button', { name: 'Back' })).toBeNull()
    expect(server.posts).toEqual([
      { path: '/api/admin/employees/bulk/hs-links/email', body: { employeeIds: server.employees.map((e) => e.id), validateOnly: true } },
    ])
    press('Email 2 people')
    expect(await dialog().findByRole('button', { name: 'Done' })).toBeTruthy()
  })

  it('AC-53.19 says that more than 80 emails may take days', async () => {
    const server = serveBulk()
    server.post = () => ({ status: 200, body: result(81) })
    await open('Email H&S links', server)

    expect(await dialog().findByText(/If your email account has a daily limit, the rest go out on the following days\./)).toBeTruthy()
  })

  it('AC-53.10 shows the refusal without a confirm button', async () => {
    const server = serveBulk()
    server.post = () => ({ status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } })
    await open('Email H&S links', server)

    expect((await dialog().findByRole('alert')).textContent).toContain('You do not have permission to do this.')
    expect(dialog().queryByRole('button', { name: /^Email/ })).toBeNull()
  })
})
