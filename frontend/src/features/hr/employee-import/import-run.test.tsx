import { QueryClient } from '@tanstack/react-query'
import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { chooseSpreadsheet, contents, held, press, readyPreview, serveImport, type Reply } from '@/test/employee-import'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

async function previewed() {
  renderApp('/app/employees/import')
  await chooseSpreadsheet()
  await screen.findByRole('button', { name: 'Import 2 people' })
}

describe('import: confirming', () => {
  it('AC-54.21 AC-54.27 sends the same bytes with the fingerprint and shows what was saved and what is left', async () => {
    const sent = serveImport()
    const invalidate = vi.spyOn(QueryClient.prototype, 'invalidateQueries')
    await previewed()

    await press('Import 2 people')

    expect(await screen.findByText('2 people imported')).toBeTruthy()
    expect(screen.getByText('Nobody was skipped. New site: Wiri Cold Store.')).toBeTruthy()
    expect(sent.preview).toHaveLength(1)
    // The preview and the import send the same bytes.
    expect(await contents(sent.files)).toEqual(['PK-first-file', 'PK-first-file'])
    expect(sent.files.map((file) => file.name)).toEqual(['our-people.xlsx', 'our-people.xlsx'])
    expect(sent.run[0]).toMatch(/name="previewHash"\r\n\r\nhash-1/)
    expect(screen.getByRole('link', { name: 'Go to H&S documents' }).getAttribute('href')).toBe('/app/hs-documents')
    expect(screen.getByText(/can be given to many people at once/)).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Select people in the employee list' }).getAttribute('href')).toBe('/app/employees')
    expect(screen.getByRole('link', { name: 'Go to sites' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Open employees' }).getAttribute('href')).toBe('/app/employees')
    expect(screen.getByText(/Keep your signed copies/)).toBeTruthy()
    expect(screen.getByText(/CoreSuite can warn you about a visa only when its expiry date is entered/)).toBeTruthy() // AC-56.18
    expect(screen.getByRole('link', { name: 'See who is missing' }).getAttribute('href')).toBe('/app/employees?task=right-to-work-missing')
    for (const queryKey of [['employees'], ['sites'], ['dashboard']]) expect(invalidate).toHaveBeenCalledWith({ queryKey })
    expect(document.activeElement?.textContent).toContain('2 people imported')
  })

  it('AC-54.22 sends one request for a double click and says it is importing', async () => {
    const answer = held<Reply>()
    const sent = serveImport({ run: () => answer.promise })
    await previewed()
    const button = screen.getByRole<HTMLButtonElement>('button', { name: 'Import 2 people' })

    fireEvent.click(button)
    fireEvent.click(button)

    await vi.waitFor(() => expect(button.disabled).toBe(true))
    expect(screen.getByRole('status').textContent).toBe('Importing…')
    answer.release({ status: 200, body: { imported: 2, skipped: 1, sitesCreated: [] } })
    expect(await screen.findByText('1 skipped, because they are already in CoreSuite or have left. No new site.')).toBeTruthy()
    expect(sent.run).toHaveLength(1)
  })

  it('AC-54.22 checks the held file again after a 409 and says that the result has changed', async () => {
    let previews = 0
    const sent = serveImport({
      preview: () => ({ status: 200, body: readyPreview(++previews === 1 ? {} : { previewHash: 'hash-2', toImport: 1 }) }),
      run: () => ({ status: 409, body: { title: 'Conflict', errors: { status: ['changed'] } } }),
    })
    await previewed()

    await press('Import 2 people')

    expect(await screen.findByText('The result has changed')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Import 1 person' })).toBeTruthy()
    expect(sent.preview).toHaveLength(2)
    expect(await contents(sent.files)).toEqual(['PK-first-file', 'PK-first-file', 'PK-first-file'])
    expect(document.activeElement?.textContent).toContain('The result has changed')
  })

  it('AC-54.22 keeps saying that nothing was imported while the check after a 409 keeps failing', async () => {
    let previews = 0
    serveImport({
      preview: () => (++previews === 1 ? { status: 200, body: readyPreview() } : { status: 500 }),
      run: () => ({ status: 409, body: { title: 'Conflict', errors: { status: ['changed'] } } }),
    })
    await previewed()

    await press('Import 2 people')
    expect((await screen.findByRole('alert')).textContent).toContain('could not be checked again')
    await press('Check again')

    await vi.waitFor(() => expect(previews).toBe(3))
    expect((await screen.findByRole('alert')).textContent).toContain('Nothing was imported.')
    expect(screen.queryByRole('button', { name: /^Import \d/ })).toBeNull()
  })

  it('AC-54.24 claims neither success nor failure when the connection is lost, and offers to check again', async () => {
    const sent = serveImport({ run: () => Promise.reject(new TypeError('Failed to fetch')) })
    const invalidate = vi.spyOn(QueryClient.prototype, 'invalidateQueries')
    await previewed()

    await press('Import 2 people')

    expect((await screen.findByRole('alert')).textContent).toContain('We could not confirm the import')
    expect(screen.queryByRole('button', { name: /^Import \d/ })).toBeNull()
    expect(screen.queryByText(/(person|people) imported$/)).toBeNull()
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['employees'] })
    await press('Check again')
    expect(await screen.findByRole('button', { name: 'Import 2 people' })).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
    expect(sent.preview).toHaveLength(2)
    expect(document.activeElement?.textContent).toBe('our-people.xlsx')
  })

  /** The import's answer was lost, and "Check again" gets `again`. */
  async function checkAgainAfterLost(again: Reply, run: () => Reply | Promise<Reply> = () => Promise.reject(new TypeError('Failed to fetch'))) {
    let previews = 0
    serveImport({ preview: () => (++previews === 1 ? { status: 200, body: readyPreview() } : again), run })
    const router = renderApp('/app/employees/import')
    await chooseSpreadsheet()
    await press('Import 2 people')
    await press('Check again')
    return router
  }

  it.each([
    ['403', { status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } }, 'You do not have permission to do this.'],
    ['400', { status: 400, body: { title: 'x', errors: { file: ['The file has no rows.'] } } }, 'The file has no rows.'],
  ])('AC-54.1 a %s on "Check again" drops the file, shows and focuses the refusal, and leaves nothing unsaved', async (_, again, message) => {
    const router = await checkAgainAfterLost(again)

    expect((await screen.findByRole('alert')).textContent).toBe(message)
    const input = screen.getByLabelText<HTMLInputElement>('Spreadsheet')
    expect(document.activeElement).toBe(input)
    expect(input.getAttribute('aria-describedby')).toContain(screen.getByRole('alert').id)
    expect(screen.queryByRole('button', { name: 'Check again' })).toBeNull()
    expect(screen.queryByText('our-people.xlsx')).toBeNull()
    fireEvent.click(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', { name: 'Employees' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe('/app/employees'))
    expect(screen.queryByRole('alertdialog')).toBeNull()
  })

  it('AC-54.23 says that CoreSuite is busy when "Check again" after a lost import is answered with 503, and claims no more', async () => {
    await checkAgainAfterLost({ status: 503 })

    const alert = await screen.findByRole('alert')
    await vi.waitFor(() => expect(alert.isConnected ? alert.textContent : screen.getByRole('alert').textContent).toContain('CoreSuite is busy'))
    expect(screen.getByRole('alert').textContent).toContain('We still do not know whether the import was saved.')
    expect(screen.getByRole('alert').textContent).not.toContain('Nothing was imported')
    expect(screen.getByRole('button', { name: 'Check again' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: /^Import \d/ })).toBeNull()
  })

  it('AC-54.23 says that CoreSuite is busy and nothing was imported when the check after a 409 is answered with 503', async () => {
    let previews = 0
    serveImport({
      preview: () => (++previews === 1 ? { status: 200, body: readyPreview() } : { status: 503 }),
      run: () => ({ status: 409, body: { title: 'Conflict', errors: { status: ['changed'] } } }),
    })
    await previewed()

    await press('Import 2 people')

    const text = (await screen.findByRole('alert')).textContent
    expect(text).toContain('CoreSuite is busy')
    expect(text).toContain('Nothing was imported.')
  })

  it('AC-54.23 offers the same file again after a 503', async () => {
    let busy = true
    const sent = serveImport({ run: () => (busy ? { status: 503 } : { status: 200, body: { imported: 2, skipped: 0, sitesCreated: [] } }) })
    await previewed()

    await press('Import 2 people')
    expect((await screen.findByRole('alert')).textContent).toContain('CoreSuite is busy and nothing was imported. Try again.')
    busy = false
    await press('Import 2 people')

    expect(await screen.findByText('2 people imported')).toBeTruthy()
    expect(sent.run).toHaveLength(2)
    expect(sent.run[1]).toMatch(/name="previewHash"\r\n\r\nhash-1/)
  })

  it('AC-54.20 returns to the file field when the server refuses the file', async () => {
    serveImport({ run: () => ({ status: 400, body: { title: 'x', errors: { file: ['There is nobody to import.'] } } }) })
    await previewed()

    await press('Import 2 people')

    expect((await screen.findByRole('alert')).textContent).toBe('There is nobody to import.')
    expect(screen.getByLabelText('Spreadsheet')).toBeTruthy()
  })

  it('AC-54.1 says so when the permission was taken away meanwhile', async () => {
    serveImport({ run: () => ({ status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } }) })
    await previewed()

    await press('Import 2 people')

    expect((await screen.findByRole('alert')).textContent).toContain('You do not have permission to do this.')
  })
})
