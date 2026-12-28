import { QueryClient } from '@tanstack/react-query'
import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { chooseSpreadsheet, held, press, serveImport, type Reply } from '@/test/employee-import'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const cancel = () => press('Cancel')
const asked = async (name: string) => within(await screen.findByRole('alertdialog', { name }))

describe('import: leaving the page', () => {
  it('AC-54.24 asks before leaving with a chosen file that was not imported', async () => {
    serveImport()
    const router = renderApp('/app/employees/import')
    await chooseSpreadsheet()
    await screen.findByRole('button', { name: 'Import 2 people' })

    await cancel()

    fireEvent.click((await asked('Discard changes?')).getByRole('button', { name: 'Discard changes' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe('/app/employees'))
  })

  it('AC-54.24 asks its own question while the import runs, and still refreshes the lists after the page was left', async () => {
    const answer = held<Reply>()
    serveImport({ run: () => answer.promise })
    const invalidate = vi.spyOn(QueryClient.prototype, 'invalidateQueries')
    const router = renderApp('/app/employees/import')
    await chooseSpreadsheet()
    await press('Import 2 people')
    await vi.waitFor(() => expect(screen.getByRole('status').textContent).toBe('Importing…'))

    // The buttons of the page are disabled while it imports; a link of the shell is how a member leaves.
    fireEvent.click(within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', { name: 'Employees' }))

    const question = await asked('The import is still running')
    expect(question.getByText(/Either everyone is imported or nobody/)).toBeTruthy()
    expect(document.activeElement).toBe(question.getByRole('button', { name: 'Stay on this page' }))
    fireEvent.click(question.getByRole('button', { name: 'Leave' }))
    await vi.waitFor(() => expect(router.state.location.pathname).toBe('/app/employees'))
    expect(invalidate).not.toHaveBeenCalled()
    answer.release({ status: 200, body: { imported: 2, skipped: 0, sitesCreated: [] } })

    await vi.waitFor(() => expect(invalidate).toHaveBeenCalledWith({ queryKey: ['employees'] }))
  })

  it('does not ask after a finished import', async () => {
    serveImport()
    const router = renderApp('/app/employees/import')
    await chooseSpreadsheet()
    await press('Import 2 people')

    fireEvent.click(await screen.findByRole('link', { name: 'Open employees' }))

    await vi.waitFor(() => expect(router.state.location.pathname).toBe('/app/employees'))
    expect(screen.queryByRole('alertdialog')).toBeNull()
  })
})
