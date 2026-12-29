import { act, fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { chooseInBrowser } from '@/test/choose-file'
import { chooseSpreadsheet, held, importRow, press, readyPreview, serveImport, spreadsheet, type Reply } from '@/test/employee-import'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import { previewImport } from './employee-import-api'

vi.mock('@/auth/userManager')
// The real calls, watched: a test can wait for the very answer it releases.
vi.mock('./employee-import-api', { spy: true })

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const errorPreview = readyPreview({
  toImport: 1,
  skipped: 2,
  withErrors: 1,
  rows: [
    importRow(2, 'Aroha Ngata', { siteName: 'wiri  cold store', problems: [{ column: 'Phone', message: 'a leading 0 may be missing.', isWarning: true }] }),
    importRow(3, 'Mei Lin', { outcome: 'Error', startDate: null, problems: [{ column: 'StartDate', message: 'this is not a date.', isWarning: false }] }),
    importRow(4, 'Grace Holm', { outcome: 'AlreadyEmployed', existingEmployeeId: 'e-1' }),
    importRow(5, 'Peter Marsh', { outcome: 'FormerEmployee', existingEmployeeId: 'e-2' }),
  ],
  ignoredColumns: ['Payroll no.'],
})
const rowNames = () => screen.getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('cell')[2]!.firstChild!.textContent)

describe('import: choosing and checking the file', () => {
  it('AC-54.3 AC-54.2 says who the import is for, that the file is not kept, and offers the template', async () => {
    serveImport()
    renderApp('/app/employees/import')

    expect(await screen.findByRole('heading', { level: 1, name: 'Import employees' })).toBeTruthy()
    expect(screen.getByText('already work')).toBeTruthy()
    expect(screen.getByText(/Invite new hires as candidates/)).toBeTruthy()
    expect(screen.getByText(/the file itself is not kept/)).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download template' })).toBeTruthy()
    expect(within(screen.getByRole('list', { name: 'Steps' })).getByText('Choose a file').closest('li')!.getAttribute('aria-current')).toBe('step')
  })

  it.each(['sensitive_data.read', 'pay.read'] as const)('AC-54.1 refuses the page to a member who lacks only %s and asks the import for nothing', async (missing) => {
    const needed = ['employees.manage', 'sites.manage', 'sensitive_data.read', 'pay.read'] as const
    signInAs('Admin', ['employees.read', ...needed.filter((permission) => permission !== missing)])
    const sent = serveImport()
    renderApp('/app/employees/import')

    expect(await screen.findByText('You do not have access to this page.')).toBeTruthy()
    expect(screen.queryByLabelText('Spreadsheet')).toBeNull()
    expect(sent.preview).toEqual([])
  })

  it('AC-54.5 shows the reason a file is refused at the file field', async () => {
    serveImport({ preview: () => ({ status: 400, body: { title: 'x', errors: { file: ['The file has no rows.'] } } }) })
    renderApp('/app/employees/import')

    await chooseSpreadsheet()

    expect((await screen.findByRole('alert')).textContent).toBe('The file has no rows.')
    expect(screen.getByLabelText('Spreadsheet').getAttribute('aria-invalid')).toBe('true')
  })

  // Chromium fires no `change` for the same path again while the field still holds it.
  it.each([
    ['the server', 'PK-first-file'],
    ['the size limit', 'x'.repeat(2 * 1024 * 1024 + 1)],
  ])('AC-54.5 empties the file field after a file refused by %s, so the corrected one can be chosen under the same name', async (_by, content) => {
    serveImport({ preview: () => ({ status: 400, body: { title: 'x', errors: { file: ['The file has no rows.'] } } }) })
    renderApp('/app/employees/import')
    const input = await screen.findByLabelText<HTMLInputElement>('Spreadsheet')
    input.focus()

    chooseInBrowser(input, spreadsheet(content))

    expect(await screen.findByRole('alert')).toBeTruthy()
    expect(input.value).toBe('')
    expect(screen.getByText('our-people.xlsx')).toBeTruthy()
    expect(screen.getByLabelText('Spreadsheet')).toBe(input)
    expect(document.activeElement).toBe(input)
  })

  it('AC-54.5 does not send a file over 2 MB', async () => {
    const sent = serveImport()
    renderApp('/app/employees/import')

    await chooseSpreadsheet(spreadsheet('x'.repeat(2 * 1024 * 1024 + 1)))

    expect((await screen.findByRole('alert')).textContent).toContain('larger than 2 MB')
    expect(sent.preview).toEqual([])
  })

  it('AC-54.5 asks to choose the file again when the browser cannot read it', async () => {
    const sent = serveImport()
    renderApp('/app/employees/import')
    const file = spreadsheet()
    file.arrayBuffer = () => Promise.reject(new Error('locked'))

    await chooseSpreadsheet(file)

    expect((await screen.findByRole('alert')).textContent).toContain('Choose the file again')
    expect(sent.preview).toEqual([])
  })

  it('offers to check again when the check itself fails', async () => {
    let fails = true
    serveImport({ preview: () => (fails ? { status: 500 } : { status: 200, body: readyPreview() }) })
    renderApp('/app/employees/import')

    await chooseSpreadsheet()
    expect((await screen.findByRole('alert')).textContent).toContain('could not be checked')
    fails = false
    await press('Check again')

    expect(await screen.findByRole('button', { name: 'Import 2 people' })).toBeTruthy()
  })

  it('AC-54.23 says that CoreSuite is busy when the check is answered with 503', async () => {
    serveImport({ preview: () => ({ status: 503 }) })
    renderApp('/app/employees/import')

    await chooseSpreadsheet()

    expect((await screen.findByRole('alert')).textContent).toBe('CoreSuite is busy. Try again.')
    expect(screen.getByRole('button', { name: 'Check again' })).toBeTruthy()
  })

  it('does not let the answer for an earlier file win over the later one', async () => {
    const first = held<Reply>()
    let calls = 0
    serveImport({ preview: () => (++calls === 1 ? first.promise : { status: 200, body: readyPreview() }) })
    renderApp('/app/employees/import')

    await chooseSpreadsheet()
    await vi.waitFor(() => expect(calls).toBe(1))
    expect(screen.getByRole('status').textContent).toBe('Checking the file… Nothing is saved.')
    await chooseSpreadsheet(spreadsheet('PK-second', 'second.xlsx'))
    await screen.findByRole('button', { name: 'Import 2 people' })
    // The page waits for this call since before the test does, so it has had its turn when this one gets the answer.
    await act(async () => {
      first.release({ status: 200, body: readyPreview({ toImport: 9 }) })
      await vi.mocked(previewImport).mock.results[0]!.value
    })

    expect(screen.queryByRole('button', { name: 'Import 9 people' })).toBeNull()
    expect(screen.getByRole('heading', { name: 'second.xlsx' })).toBeTruthy()
  })
})

describe('import: the preview', () => {
  it('AC-54.18 AC-54.8 opens on To fix with the counts, the columns and every problem of the rows', async () => {
    serveImport({ preview: () => ({ status: 200, body: errorPreview }) })
    renderApp('/app/employees/import')

    await chooseSpreadsheet()

    expect((await screen.findByRole('alert')).textContent).toContain('1 row needs fixing before you can import')
    expect(screen.getByRole('button', { name: 'To fix 1' }).getAttribute('aria-pressed')).toBe('true')
    expect(rowNames()).toEqual(['Mei Lin'])
    expect(screen.getByRole('row', { name: /Mei Lin/ }).textContent).toContain('Start date: this is not a date.')
    expect(screen.getByText('1 person; 2 skipped; 1 to fix')).toBeTruthy()
    expect(screen.getByText('Wiri Cold Store (1 person), created without an address')).toBeTruthy()
    expect(screen.getByText('Phone (2). The details are not shown here.')).toBeTruthy()
    expect(screen.getByText('Column “Payroll no.”: it is not part of the template.')).toBeTruthy()
    // AC-54.20: no import while a row has an error.
    expect(screen.queryByRole('button', { name: /^Import \d/ })).toBeNull()
    expect(screen.getByRole('button', { name: 'Upload corrected file' })).toBeTruthy()
    expect(document.activeElement?.textContent).toContain('1 row needs fixing')
  })

  it('AC-54.6 AC-54.9 AC-54.10 AC-54.11 shows dates with the month as a word, warnings, and skipped people with a link', async () => {
    serveImport({ preview: () => ({ status: 200, body: errorPreview }) })
    renderApp('/app/employees/import')
    await chooseSpreadsheet()

    await press('All 4')

    expect(rowNames()).toEqual(['Aroha Ngata', 'Mei Lin', 'Grace Holm', 'Peter Marsh'])
    const aroha = screen.getByRole('row', { name: /Aroha/ })
    expect(aroha.textContent).toContain('9 Mar 2026')
    expect(aroha.textContent).toContain('Check: Phone: a leading 0 may be missing.')
    expect(within(aroha).getByText('New')).toBeTruthy()
    const grace = within(screen.getByRole('row', { name: /Grace/ }))
    expect(grace.getByText('Already in CoreSuite')).toBeTruthy()
    expect(grace.getByRole('link', { name: 'Open employee' }).getAttribute('href')).toBe('/app/employees/e-1')
    const peter = screen.getByRole('row', { name: /Peter/ })
    expect(peter.textContent).toContain('Former employee')
    expect(peter.textContent).toContain('Invite them as a candidate if they come back.')
    await press('Skipped 2')
    expect(rowNames()).toEqual(['Grace Holm', 'Peter Marsh'])
    await press('To import 1')
    expect(rowNames()).toEqual(['Aroha Ngata'])
  })

  it('AC-54.6 shows when a site assignment starts, with the month as a word', async () => {
    const rows = [importRow(2, 'Aroha Ngata', { siteName: 'Wiri', siteStartDate: '2025-04-03' }), importRow(3, 'Sione Tau', { siteName: 'Wiri' })]
    serveImport({ preview: () => ({ status: 200, body: readyPreview({ rows }) }) })
    renderApp('/app/employees/import')

    await chooseSpreadsheet()

    expect((await screen.findByRole('row', { name: /Aroha/ })).textContent).toContain('from 3 Apr 2025')
    expect(screen.getByRole('row', { name: /Sione/ }).textContent).not.toContain('from')
  })

  it('AC-54.20 offers no import when there is nobody to import', async () => {
    const body = readyPreview({ toImport: 0, skipped: 1, newSites: [], personalColumns: [], rows: [importRow(2, 'Grace Holm', { outcome: 'AlreadyEmployed', existingEmployeeId: 'e-1' })] })
    serveImport({ preview: () => ({ status: 200, body }) })
    renderApp('/app/employees/import')

    await chooseSpreadsheet()

    expect(await screen.findByText('There is nobody to import')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /^Import \d/ })).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'To fix 0' }))
    expect(screen.getByText('No rows in this group.')).toBeTruthy()
    await press('Choose another file')
    expect(await screen.findByLabelText('Spreadsheet')).toBeTruthy()
    expect(document.activeElement?.textContent).toBe('Upload')
  })

  it('AC-54.17 says what happens when a preview without errors is imported', async () => {
    serveImport()
    renderApp('/app/employees/import')

    await chooseSpreadsheet()

    expect(await screen.findByText(/Without a site start date, a site assignment starts today/)).toBeTruthy()
    expect(screen.getByRole('button', { name: 'All 2' }).getAttribute('aria-pressed')).toBe('true')
    expect(document.activeElement?.textContent).toBe('our-people.xlsx')
  })
})
