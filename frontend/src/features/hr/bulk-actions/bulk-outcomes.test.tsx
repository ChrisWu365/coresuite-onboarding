import { QueryClient } from '@tanstack/react-query'
import { fireEvent, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { dialog, openAction, press, result, serveBulk } from '@/test/bulk-actions'
import { renderApp } from '@/test/render-app'
import { depot } from '@/test/sites'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

/** The check answers as usual; the action gets `status` with a body the mock of the API cannot express. */
function breakAction(status: number, text: string) {
  const answer = vi.mocked(fetch).getMockImplementation()!
  vi.mocked(fetch).mockImplementation(async (input, init) => {
    const request = input as Request
    if (request.method !== 'POST') return answer(input, init)
    const body = (await request.clone().json()) as { validateOnly: boolean }
    return body.validateOnly ? answer(input, init) : new Response(text, { status, headers: { 'Content-Type': 'application/json' } })
  })
}

async function atSiteReview(server = serveBulk()) {
  renderApp('/app/employees')
  await openAction('Assign to a site')
  const select = () => dialog().findByRole<HTMLSelectElement>('combobox', { name: 'Site' })
  await waitFor(async () => expect((await select()).options.length).toBeGreaterThan(1))
  fireEvent.change(await select(), { target: { value: depot.id } })
  press('Check')
  await dialog().findByRole('button', { name: /^Assign \d/ })
  return server
}

const unknown = 'The connection was lost or the server had a problem, so it may have been saved. Check again: people who are already done are left out.'
const confirm = () => fireEvent.click(dialog().getByRole('button', { name: /^Assign \d/ }))

describe('what the dialog says after the action', () => {
  it.each([
    ['a 500', 500, '{"title":"Server error"}'],
    ['a 502 from the proxy', 502, '<html>Bad gateway</html>'],
    ['a 504 without a body', 504, ''],
    ['an unreadable answer', 200, '<html>'],
  ])('AC-53.12 says the result is unknown after %s and reloads the lists', async (_, status, text) => {
    const server = await atSiteReview()
    breakAction(status, text)
    const before = server.gets.filter((path) => path.startsWith('/api/admin/employees?')).length
    confirm()

    expect(await dialog().findByText('We could not confirm the result')).toBeTruthy()
    expect(dialog().getByText(unknown)).toBeTruthy()
    expect(dialog().queryByText(/Nothing was changed/)).toBeNull()
    await waitFor(() => expect(server.gets.filter((path) => path.startsWith('/api/admin/employees?')).length).toBeGreaterThan(before))
  })

  it.each([
    ['a problem', '{"title":"Too many requests"}'],
    ['a text', '<html>slow down</html>'],
  ])('AC-53.8 a 429 with %s says that nothing was changed', async (_, text) => {
    await atSiteReview()
    breakAction(429, text)
    confirm()

    expect(await dialog().findByText('This did not work')).toBeTruthy()
    expect(dialog().getByText('Nothing was changed. Try again.')).toBeTruthy()
  })

  it('AC-53.13 reads everything the action changed again', async () => {
    const invalidate = vi.spyOn(QueryClient.prototype, 'invalidateQueries')
    await atSiteReview()
    confirm()
    await dialog().findByRole('button', { name: 'Done' })

    for (const queryKey of [['employees'], ['sites'], ['sites', 'assignments', depot.id], ['hs-documents'], ['dashboard'], ['email-outbox']]) {
      expect(invalidate).toHaveBeenCalledWith({ queryKey })
    }
    invalidate.mockRestore()
  })

  it('AC-53.16 says that a document was not found', async () => {
    const server = serveBulk()
    server.post = () => ({ status: 404, body: { title: 'Not Found' } })
    renderApp('/app/employees')
    await openAction('Assign H&S documents')
    fireEvent.click(await dialog().findByRole('checkbox', { name: /Site safety rules/ }))
    press('Check')

    expect((await dialog().findByRole('alert')).textContent).toContain('A document was not found.')
  })

  it.each([
    ['Assign to a site', /^Assign \d/],
    ['Assign H&S documents', /^Assign to \d/],
    ['Email H&S links', /^Email \d/],
  ])('AC-53.8 %s with nobody done claims no email and no change', async (action, button) => {
    const server = serveBulk()
    server.post = ({ body }) => ({ status: 200, body: body.validateOnly ? result(3) : result(0, [['Ana', 'HasLeft']]) })
    renderApp('/app/employees')
    await openAction(action)
    if (action === 'Assign to a site') {
      await waitFor(() => expect(dialog().getByRole<HTMLSelectElement>('combobox', { name: 'Site' }).options.length).toBeGreaterThan(1))
      fireEvent.change(dialog().getByRole('combobox', { name: 'Site' }), { target: { value: depot.id } })
      press('Check')
    }
    if (action === 'Assign H&S documents') {
      fireEvent.click(await dialog().findByRole('checkbox', { name: /Site safety rules/ }))
      press('Check')
    }
    fireEvent.click(await dialog().findByRole('button', { name: button }))
    await dialog().findByRole('button', { name: 'Done' })

    expect(dialog().getByRole('status').textContent).toBe('Nothing was changed.')
  })
})
