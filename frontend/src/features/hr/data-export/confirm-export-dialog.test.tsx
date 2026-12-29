import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { exportOf, serveExports } from '@/test/data-export'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

const clicked: { href: string; download: boolean }[] = []

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  clicked.length = 0
  // jsdom cannot download; the link the page clicks is recorded instead.
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
    clicked.push({ href: this.getAttribute('href') ?? '', download: this.hasAttribute('download') })
  })
})

afterEach(() => {
  vi.restoreAllMocks()
})

const prepared = exportOf({ id: 'new-1', status: 'Prepared', fileCount: null, sizeBytes: null, endedAt: null })

async function openDialog() {
  renderApp('/app/export')
  await screen.findByText('No exports yet')
  fireEvent.click(screen.getByRole('button', { name: 'Export data' }))
  const dialog = within(screen.getByRole('dialog', { name: 'Confirm that it is you' }))
  const code = dialog.getByLabelText<HTMLInputElement>('6-digit code')
  const start = dialog.getByRole<HTMLButtonElement>('button', { name: 'Start the download' })
  const type = (value: string) => fireEvent.change(code, { target: { value } })
  return { dialog, code, start, type }
}

describe('confirming an export', () => {
  it('AC-51.2 asks for a one-time code and sends nothing without six digits', async () => {
    const api = serveExports([])
    const { dialog, code, start, type } = await openDialog()

    expect(code.getAttribute('inputmode')).toBe('numeric')
    expect(code.getAttribute('autocomplete')).toBe('one-time-code')
    type('12345')
    fireEvent.click(start)

    expect(await dialog.findByText('Type the 6 digits your authenticator app shows.')).toBeTruthy()
    expect(api.posts()).toEqual([])
  })

  it('AC-51.2 AC-51.22 sends the code without blanks, then starts the download and shows it running', async () => {
    const api = serveExports([], () => {
      api.exports = [prepared]
      return { status: 201, body: prepared }
    })
    const { start, type } = await openDialog()

    type(' 418 203 ')
    fireEvent.click(start)

    expect(await screen.findByText('The export is running')).toBeTruthy()
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(api.posts()).toEqual([{ code: '418203' }])
    expect(clicked).toEqual([{ href: '/api/data-exports/new-1/file', download: true }])
    expect(screen.getByRole('table').textContent).toContain('Starting')
  })

  it('AC-51.2 sends one request for a double click and cannot be closed meanwhile', async () => {
    const api = serveExports([], () => ({ status: 201, body: prepared }))
    const { dialog, start, type } = await openDialog()

    type('418203')
    fireEvent.click(start)
    fireEvent.click(start)

    expect(await dialog.findByText('Checking the code…')).toBeTruthy()
    expect(start.disabled).toBe(true)
    expect(dialog.getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(true)
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.posts()).toEqual([{ code: '418203' }])
    expect(clicked).toHaveLength(1)
  })

  it('AC-51.2 shows a wrong or used code under the field and starts nothing', async () => {
    const message = 'The code is wrong or was already used. Wait for the next code and try again.'
    serveExports([], () => ({ status: 400, body: { title: 'Invalid', errors: { code: [message] } } }))
    const { dialog, code, start, type } = await openDialog()

    type('000000')
    fireEvent.click(start)

    expect(await dialog.findByText(message)).toBeTruthy()
    expect(code.getAttribute('aria-describedby')).toBe('export-code-error')
    expect(clicked).toEqual([])
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it.each([
    ['a locked account', 'AC-51.2', 409, { title: 'Conflict', errors: { status: ['Too many wrong codes: your account is locked for 5 minutes.'] } }, 'Too many wrong codes: your account is locked for 5 minutes.'],
    ['a running export', 'AC-51.20', 409, { title: 'Conflict', errors: { status: ['An export of this company is running.'] } }, 'An export of this company is running.'],
    ['a busy server', 'AC-51.20', 503, { title: 'The server is busy. Try again later.' }, 'The server is busy. Try again later.'],
    ['a permission lost meanwhile', 'AC-51.1', 403, { title: 'Forbidden', reason: 'permission_denied' }, 'You do not have permission to do this.'],
  ])('shows the message for %s (%s)', async (_case, _ac, status, body, message) => {
    serveExports([], () => ({ status, body }))
    const { start, type } = await openDialog()

    type('418203')
    fireEvent.click(start)

    expect(await screen.findByText(message)).toBeTruthy()
    expect(clicked).toEqual([])
  })
})
