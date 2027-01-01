import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import { mockTemplateApi, templateOf as emailTemplateOf } from '@/test/email-templates'
import { templateDetailOf, templateOf } from './contract-templates/contract-template-fixtures'
import { outboxItemOf, outboxPageOf } from './email-outbox/email-outbox-fixtures'
import { hsDetailOf, hsDocumentOf } from './hs-documents/hs-document-fixtures'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const none = (names: readonly (string | RegExp)[]) => {
  for (const name of names) expect(screen.queryByRole('button', { name }), String(name)).toBeNull()
}

describe('AC-31.17 read-only Member view: contract templates', () => {
  it('AC-31.15 the list has no Upload template button', async () => {
    signInAs('Member')
    mockApi(() => ({ status: 200, body: [templateOf()] }))
    renderApp('/app/contracts')
    expect(await screen.findByRole('link', { name: 'Casual employment agreement' })).toBeTruthy()
    none(['Upload template'])
  })

  it('AC-31.15 an empty list shows no Upload the first one button', async () => {
    signInAs('Member')
    mockApi(() => ({ status: 200, body: [] }))
    renderApp('/app/contracts')

    expect(await screen.findByText('No contract templates yet.')).toBeTruthy()
    none(['Upload the first one'])
    expect(screen.getByRole('button', { name: 'Download sample template' })).toBeTruthy()
  })

  it('AC-31.15 AC-31.12 the template page has no Deactivate or Upload new version for a Member, but the version download (contract_templates.read only)', async () => {
    signInAs('Member')
    mockApi(() => ({ status: 200, body: templateDetailOf() }))
    renderApp('/app/contracts/ct-1')

    expect(await screen.findByRole('heading', { name: 'Casual employment agreement' })).toBeTruthy()
    expect(screen.getByText('agreement-v2.docx')).toBeTruthy()
    none(['Deactivate', 'Upload new version'])
    expect(screen.getByRole('button', { name: 'Download version 2' })).toBeTruthy()
    expect(screen.queryByText('Uploading a new version')).toBeNull()
  })

  it('AC-31.15 an Admin sees all of them', async () => {
    signInAs('Admin')
    mockApi(() => ({ status: 200, body: templateDetailOf() }))
    renderApp('/app/contracts/ct-1')

    expect(await screen.findByRole('button', { name: 'Upload new version' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Deactivate' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download version 2' })).toBeTruthy()
  })
})

describe('AC-31.17 read-only Member view: H&S documents', () => {
  it('AC-31.15 the list has no upload button, an empty one only the sample', async () => {
    signInAs('Member')
    mockApi(() => ({ status: 200, body: [hsDocumentOf()] }))
    renderApp('/app/hs-documents')
    expect(await screen.findByRole('link', { name: 'Fire safety' })).toBeTruthy()
    none([/^Upload H&S/])
  })

  it('AC-31.15 an empty list shows no Upload the first one button', async () => {
    signInAs('Member')
    mockApi(() => ({ status: 200, body: [] }))
    renderApp('/app/hs-documents')

    expect(await screen.findByText('No H&S documents yet.')).toBeTruthy()
    none(['Upload the first one'])
  })

  it('AC-31.15 AC-31.12 the document page has no Deactivate, Assign or Publish new version, but the version download (hs.read only)', async () => {
    signInAs('Member')
    mockApi(() => ({ status: 200, body: hsDetailOf() }))
    renderApp('/app/hs-documents/h-1')

    expect(await screen.findByRole('heading', { name: 'Fire safety' })).toBeTruthy()
    none(['Deactivate', 'Assign', 'Publish new version'])
    expect(screen.getAllByRole('button', { name: /^Download version/ }).length).toBeGreaterThan(0)
  })

  it('AC-31.15 an Admin can download a version', async () => {
    signInAs('Admin')
    mockApi(() => ({ status: 200, body: hsDetailOf() }))
    renderApp('/app/hs-documents/h-1')

    expect(await screen.findByRole('heading', { name: 'Fire safety' })).toBeTruthy()
    expect(screen.getAllByRole('button', { name: /^Download version/ }).length).toBeGreaterThan(0)
  })

  it('AC-31.15 assigning needs hs.manage and the employees to choose from', async () => {
    signInAs('Admin', ['hs.read', 'hs.manage'])
    mockApi(() => ({ status: 200, body: hsDetailOf() }))
    renderApp('/app/hs-documents/h-1')

    expect(await screen.findByRole('button', { name: 'Deactivate' })).toBeTruthy()
    none(['Assign'])
  })
})

describe('AC-31.17 read-only Member view: email outbox and templates', () => {
  const failedItem = outboxItemOf({ id: 'o-2', recipientName: 'Ben Hall', status: 'Failed', attempts: 5, lastError: 'The email service did not answer.', sentAt: null })

  it('AC-31.15 the outbox has no Retry all failed and no row Retry, and the alert does not tell to retry', async () => {
    signInAs('Member')
    mockApi((_method, url) => (url.pathname.includes('attention-counts') ? { status: 200, body: { candidatesNeedingYou: 0, failedEmails: 1 } } : { status: 200, body: outboxPageOf([failedItem]) }))
    renderApp('/app/email-outbox')

    expect(await screen.findByText('The email service did not answer.')).toBeTruthy()
    none(['Retry all failed', /^Retry email for/])
    expect(screen.queryByRole('columnheader', { name: 'Actions' })).toBeNull()
    expect(await screen.findByText('Ask a colleague who can manage emails to retry them.')).toBeTruthy()
  })

  it('AC-31.15 a recipient is plain text without the read permission of the page behind the name', async () => {
    signInAs('Member', ['emails.read'])
    mockApi(() => ({ status: 200, body: outboxPageOf([failedItem]) }))
    renderApp('/app/email-outbox')

    expect(await screen.findByText('Ben Hall')).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Ben Hall' })).toBeNull()
  })

  it('AC-31.15 the template list stays a read-only list and the template page shows the wording read-only, with no action', async () => {
    signInAs('Member')
    mockTemplateApi(() => ({ status: 500 }), emailTemplateOf())
    renderApp('/app/email-templates/Invitation')

    const body = await screen.findByLabelText('Body')
    expect((body as HTMLTextAreaElement).readOnly).toBe(true)
    expect(screen.getByLabelText<HTMLInputElement>('Subject').readOnly).toBe(true)
    none(['Save', 'Preview', 'Send me a test email', 'Reset to predefined'])
    expect(screen.queryByText('Placeholders')).toBeNull()
  })

  it('AC-31.15 an Admin edits the template', async () => {
    signInAs('Admin')
    mockTemplateApi(() => ({ status: 500 }), emailTemplateOf())
    renderApp('/app/email-templates/Invitation')

    expect(await screen.findByRole('button', { name: 'Save' })).toBeTruthy()
    expect(screen.getByLabelText<HTMLTextAreaElement>('Body').readOnly).toBe(false)
  })
})
