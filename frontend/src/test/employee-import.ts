import { fireEvent, screen } from '@testing-library/react'
import { vi } from 'vitest'
import type { components } from '@/api/schema'
import { fileListOf } from './choose-file'
import { emptyBody } from './paged'
import { adminUser } from './render-app'
import { currentRole } from './roles'

type Preview = components['schemas']['EmployeeImportPreview']
type Row = components['schemas']['EmployeeImportRow']

export const importRow = (rowNumber: number, fullName: string, over: Partial<Row> = {}): Row => ({
  rowNumber,
  fullName,
  email: `${fullName.split(' ')[0]!.toLowerCase()}@example.com`,
  positionTitle: 'Packer',
  startDate: '2026-03-09',
  siteName: null,
  siteStartDate: null,
  outcome: 'Import',
  existingEmployeeId: null,
  problems: [],
  ...over,
})

export const readyPreview = (over: Partial<Preview> = {}): Preview => ({
  previewHash: 'hash-1',
  toImport: 2,
  skipped: 0,
  withErrors: 0,
  rows: [importRow(2, 'Aroha Ngata', { siteName: 'Wiri Cold Store' }), importRow(3, 'Sione Tau')],
  newSites: [{ name: 'Wiri Cold Store', people: 1 }],
  ignoredColumns: [],
  personalColumns: [{ column: 'Phone', rows: 2 }],
  ...over,
})

export type Reply = { status: number; body?: unknown }
type Answer = () => Reply | Promise<Reply>

// Taken before any spy, so a later test never wraps the spy of an earlier one.
type Append = (this: FormData, name: string, value: string | Blob, fileName?: string) => void
const { value: append } = Object.getOwnPropertyDescriptor(FormData.prototype, 'append') as { value: Append }

/** The two import requests as they were sent (the multipart body as text) and what answers them. */
export function serveImport(answers: { preview?: Answer; run?: Answer } = {}) {
  const sent = { preview: [] as string[], run: [] as string[], files: [] as File[] }
  // Under jsdom the request body carries the file's name but not its bytes, so the appended file is kept too.
  vi.spyOn(FormData.prototype, 'append').mockImplementation(function (this: FormData, name: string, value: string | Blob, fileName?: string) {
    if (value instanceof File) sent.files.push(value)
    if (fileName === undefined) append.call(this, name, value)
    else append.call(this, name, value, fileName)
  })
  vi.mocked(fetch).mockImplementation(async (input) => {
    const request = input as Request
    const path = new URL(request.url).pathname
    let reply: Reply = { status: 200, body: emptyBody(path) }
    if (path === '/api/admin/me') {
      reply = { status: 200, body: { ...adminUser, tenants: adminUser.tenants.map((t) => ({ ...t, ...currentRole() })) } }
    } else if (path === '/api/admin/employees/import/preview') {
      sent.preview.push(await request.clone().text())
      reply = await (answers.preview ?? (() => ({ status: 200, body: readyPreview() })))()
    } else if (path === '/api/admin/employees/import') {
      sent.run.push(await request.clone().text())
      reply = await (answers.run ?? (() => ({ status: 200, body: { imported: 2, skipped: 0, sitesCreated: ['Wiri Cold Store'] } })))()
    }
    return new Response(reply.body === undefined ? null : JSON.stringify(reply.body), { status: reply.status, headers: { 'Content-Type': 'application/json' } })
  })
  return sent
}

/** The content of every file sent, in order. */
export const contents = (files: File[]) => Promise.all(files.map(async (file) => new TextDecoder().decode(await file.arrayBuffer())))

/** Answers once `release` is called. */
export function held<T>() {
  let release!: (value: T) => void
  const promise = new Promise<T>((resolve) => {
    release = resolve
  })
  return { promise, release }
}

export const spreadsheet = (content = 'PK-first-file', name = 'our-people.xlsx') => new File([content], name)

export const chooseSpreadsheet = async (file: File = spreadsheet()) =>
  fireEvent.change(await screen.findByLabelText('Spreadsheet'), { target: { files: fileListOf(file) } })

export const press = async (name: string | RegExp) => fireEvent.click(await screen.findByRole('button', { name }))
