import { act, fireEvent, screen, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { exportOf, serveExports } from '@/test/data-export'
import { mockApi, mockUnansweredApi, renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

afterEach(() => {
  vi.useRealTimers()
})

const rows = async () => within(await screen.findByRole('table')).getAllByRole('row').slice(1)
const exportButton = () => screen.getByRole<HTMLButtonElement>('button', { name: 'Export data' })

describe('export data page', () => {
  it('AC-51.22 says what the file holds, that it must be kept safe and that the company keeps its records', async () => {
    serveExports([])
    renderApp('/app/export')

    expect(await screen.findByText('No exports yet')).toBeTruthy()
    expect(screen.getByText(/bank accounts, IRD numbers, health answers, pay rates/)).toBeTruthy()
    expect(screen.getByText(/Save it only where it is protected/)).toBeTruthy()
    expect(screen.getByText(/must keep its employment records itself/)).toBeTruthy()
    expect(screen.getByText('We email every owner when an export starts.')).toBeTruthy()
    expect(exportButton().disabled).toBe(false)
    expect(screen.queryByRole('table')).toBeNull()
  })

  it('AC-51.23 shows that the list is loading', async () => {
    mockUnansweredApi()
    renderApp('/app/export')

    expect(await screen.findByText('Loading exports…')).toBeTruthy()
    expect(screen.queryByText('No exports yet')).toBeNull()
  })

  it('AC-51.23 shows the error with a Retry that loads the list', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Boom' } }))
    renderApp('/app/export')

    expect(await screen.findByText(/The exports could not be loaded/)).toBeTruthy()
    serveExports([exportOf()])
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByText('mere.tane@example.com')).toBeTruthy()
  })

  it('AC-51.13 AC-51.18 AC-51.23 lists every result with its note, files and size, and no banner for old exports', async () => {
    serveExports([
      exportOf({ id: 'e1' }),
      exportOf({ id: 'e2', missingFileCount: 2 }),
      exportOf({ id: 'e3', status: 'Stopped', fileCount: null, sizeBytes: null }),
      exportOf({ id: 'e4', status: 'Failed', fileCount: null, sizeBytes: null }),
      exportOf({ id: 'e5', status: 'NotStarted', fileCount: null, sizeBytes: null }),
    ])
    renderApp('/app/export')

    const [done, gaps, stopped, failed, never] = await rows()
    const cells = (row: HTMLElement | undefined) => within(row!).getAllByRole('cell').map((cell) => cell.textContent)
    expect(cells(done).slice(1)).toEqual(['mere.tane@example.com', 'Completed', '6,412', '1.8 GB'])
    expect(cells(gaps)[2]).toBe('Files missing2 files missing')
    expect(cells(stopped).slice(2)).toEqual(['StoppedCancelled, connection lost, too slow or access ended', '–', '–'])
    expect(cells(failed)[2]).toBe('FailedError on the server')
    expect(cells(never)[2]).toBe('Not startedThe download never started')
    expect(screen.getByText('Nobody can change or delete this list.')).toBeTruthy()
    expect(screen.queryByText('The whole file was sent')).toBeNull()
    expect(screen.queryByText(/The export is running|The download was stopped|The export failed|The download did not start|could not be included/)).toBeNull()
  })

  it.each([
    ['Running', 'Running', true],
    ['Prepared', 'Starting', false],
  ] as const)('AC-51.22 shows a %s export as running', async (status, label, blocked) => {
    serveExports([exportOf({ status, fileCount: null, sizeBytes: null })])
    renderApp('/app/export')

    expect(await screen.findByText('The export is running')).toBeTruthy()
    expect(screen.getByText(/list of downloads/)).toBeTruthy()
    expect((await rows())[0]!.textContent).toContain(label)
    // A new request replaces one that has not started (AC-51.20), so only a running one blocks the button.
    expect(exportButton().disabled).toBe(blocked)
    expect(screen.queryByText('An export is running.') !== null).toBe(blocked)
  })

  it.each([
    [{}, 'The whole file was sent', /6,412 files, 1\.8 GB\. Open the ZIP once/],
    [{ missingFileCount: 1 }, '1 file could not be included', /manifest\.json in the ZIP names it and says why/],
    [{ status: 'Stopped' }, 'The download was stopped', /it is not complete: delete it\. Then start a new export/],
    [{ status: 'Failed' }, 'The export failed', /Something went wrong on the server/],
    [{ status: 'NotStarted' }, 'The download did not start', /may have blocked it/],
  ] as const)('AC-51.22 AC-51.23 updates by itself every 3 seconds until the export ends (%o), then stops', async (end, title, text) => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    const api = serveExports([exportOf({ status: 'Running', fileCount: null, sizeBytes: null })])
    renderApp('/app/export')
    await screen.findByText('The export is running')

    api.exports = [exportOf(end)]
    await act(() => vi.advanceTimersByTimeAsync(3000))

    expect(await screen.findByText(title)).toBeTruthy()
    expect(screen.getByText(text)).toBeTruthy()
    const asked = api.lists()
    await act(() => vi.advanceTimersByTimeAsync(10_000))
    expect(api.lists()).toBe(asked)
  })

  it('AC-51.1 refuses a member without the permission, shows no menu entry and requests nothing', async () => {
    signInAs('Admin', permissionsOf.Admin)
    const api = serveExports([])
    renderApp('/app/export')

    expect(await screen.findByRole('heading', { name: 'You do not have access to this page.' })).toBeTruthy()
    expect(within(screen.getByRole('navigation', { name: 'Main' })).queryByRole('link', { name: 'Export data' })).toBeNull()
    expect(api.lists()).toBe(0)
  })
})
