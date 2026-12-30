import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { signInLimited } from '@/test/roles'
import { found, key, mia, openBox, serveSearch, twoResults, typeIn, yard } from '@/test/search'

vi.mock('@/auth/userManager')

beforeEach(() => vi.mocked(getAccessToken).mockResolvedValue('token-123'))
afterEach(() => vi.useRealTimers())

const pause = (ms = 450) => act(() => new Promise<void>((resolve) => setTimeout(resolve, ms)))

async function setup(path = '/app/sites') {
  const api = serveSearch()
  const router = renderApp(path)
  return { ...api, router, ...(await openBox()) }
}

const activeName = (field: HTMLElement) => document.getElementById(field.getAttribute('aria-activedescendant') ?? '')?.textContent

describe('typing in the search', () => {
  it('AC-59.11 sends one request for the text after the pause, trimmed', async () => {
    const { field, requests } = await setup()

    typeIn(field, 'm')
    typeIn(field, 'mi')
    typeIn(field, 'mia ')
    await pause()

    expect(requests.map((request) => request.text)).toEqual(['mia'])
  })

  it('AC-59.12 never shows a late older answer, and aborts its request', async () => {
    const { server, field, box, requests } = await setup()
    server.answer = () => undefined

    typeIn(field, 'mi')
    await waitFor(() => expect(requests).toHaveLength(1))
    typeIn(field, 'mia')
    await waitFor(() => expect(requests).toHaveLength(2))
    requests[1]!.reply(found({ sites: { items: [yard], current: 1, past: 0 } }))
    await box.findByRole('option', { name: /Harbour Yard/ })
    requests[0]!.reply(twoResults())
    await pause(50)

    expect(requests[0]!.signal.aborted).toBe(true)
    expect(box.queryByRole('option', { name: /Mia Chen/ })).toBeNull()
  })

  it('AC-59.12 marks old results, opens nothing on Enter and sends the text at once', async () => {
    const { server, field, box, requests, router } = await setup()
    typeIn(field, 'mi')
    await box.findByRole('option', { name: /Mia Chen/ })
    server.answer = () => undefined

    typeIn(field, 'mia')

    expect(box.getByRole('listbox').getAttribute('aria-busy')).toBe('true')
    expect(field.getAttribute('aria-activedescendant')).toBeNull()
    key(field, 'Enter')
    await waitFor(() => expect(requests.map((request) => request.text)).toEqual(['mi', 'mia']), { timeout: 200 })
    expect(router.state.location.pathname).toBe('/app/sites')
    expect(screen.getByRole('dialog', { name: 'Search' })).toBeTruthy()
  })

  it('AC-59.16 moves with the arrows, wraps, and opens the active result with Enter', async () => {
    const { field, box, router } = await setup()
    typeIn(field, 'mi')
    await box.findByRole('option', { name: /Mia Chen/ })
    expect(activeName(field)).toContain('Mia Chen')

    key(field, 'ArrowUp')
    expect(activeName(field)).toContain('Ana Reid')
    key(field, 'ArrowDown')
    expect(activeName(field)).toContain('Mia Chen')
    key(field, 'ArrowDown')
    key(field, 'Enter')

    await waitFor(() => expect(router.state.location.pathname).toBe('/app/candidates/22222222-2222-4222-8222-222222222222'))
    expect(screen.queryByRole('dialog', { name: 'Search' })).toBeNull()
  })

  it('AC-59.16 leaves the keys of an input method alone', async () => {
    const { field, box, router } = await setup()
    typeIn(field, 'mi')
    await box.findByRole('option', { name: /Mia Chen/ })

    key(field, 'ArrowDown', { isComposing: true })
    key(field, 'Enter', { isComposing: true })
    key(field, 'Escape', { isComposing: true })

    expect(activeName(field)).toContain('Mia Chen')
    expect(router.state.location.pathname).toBe('/app/sites')
    expect(screen.getByRole('dialog', { name: 'Search' })).toBeTruthy()
  })

  it('AC-59.12 says it is still searching after 3 seconds, and Try again sends a new request', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    const { server, field, box, requests } = await setup()
    server.answer = () => undefined
    typeIn(field, 'mia')
    await waitFor(() => expect(requests).toHaveLength(1))
    expect(box.getByText('Searching…')).toBeTruthy()

    await act(() => vi.advanceTimersByTimeAsync(3500))
    expect(box.getByRole('status').textContent).toBe('Still searching…')
    box.getByRole('button', { name: 'Try again' }).click()

    await waitFor(() => expect(requests).toHaveLength(2))
    expect(requests[0]!.signal.aborted).toBe(true)
    expect(document.activeElement).toBe(field)
  })

  it.each([
    ['deleted and typed again', ['', 'mia']],
    ['changed and changed back', ['miab', 'mia']],
  ])('AC-59.12 waits 3 seconds anew for a text that was slow before: %s', async (_name, texts) => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    const { server, field, box, requests } = await setup()
    server.answer = () => undefined
    typeIn(field, 'mia')
    await waitFor(() => expect(requests).toHaveLength(1))
    await act(() => vi.advanceTimersByTimeAsync(3500))
    expect(box.getByRole('status').textContent).toBe('Still searching…')

    for (const text of texts) {
      typeIn(field, text)
      await act(() => vi.advanceTimersByTimeAsync(400))
    }

    expect(box.getByText('Searching…')).toBeTruthy()
    expect(box.queryByRole('button', { name: 'Try again' })).toBeNull()
    await act(() => vi.advanceTimersByTimeAsync(3000))
    expect(box.getByRole('button', { name: 'Try again' })).toBeTruthy()
  })

  it('AC-59.16 keeps the focus in the field on a press anywhere but a button or the field', async () => {
    const { field, box } = await setup()
    typeIn(field, 'mi')
    await box.findByRole('option', { name: /Mia Chen/ })

    expect(fireEvent.mouseDown(box.getByText('Employees'))).toBe(false)
    expect(fireEvent.mouseDown(box.getByRole('listbox'))).toBe(false)
    expect(fireEvent.mouseDown(box.getByText(/Esc to close/))).toBe(false)
    expect(fireEvent.mouseDown(field)).toBe(true)
    expect(fireEvent.mouseDown(box.getByRole('button', { name: 'Close' }))).toBe(true)
  })

  it('AC-59.12 says that a search failed and repeats it on Retry', async () => {
    const { server, field, box, requests } = await setup()
    server.status = 500
    typeIn(field, 'mia')
    expect((await box.findByRole('alert')).textContent).toBe('The search did not work.')
    expect(box.queryByRole('listbox')).toBeNull()
    server.status = 200

    box.getByRole('button', { name: 'Retry' }).click()

    expect(await box.findByRole('option', { name: /Mia Chen/ })).toBeTruthy()
    expect(requests).toHaveLength(2)
  })

  it('AC-59.17 is a combobox with named groups and announces the number of results', async () => {
    const { server, field, box } = await setup()
    server.answer = () => found({ employees: { items: [mia], current: 1, past: 0 } })

    typeIn(field, 'mia')
    await box.findByRole('option', { name: /Mia Chen/ })

    expect(box.getByRole('group', { name: 'Employees' })).toBeTruthy()
    expect(field.getAttribute('aria-expanded')).toBe('true')
    expect(box.getByRole('status').textContent).toBe('1 result')
  })

  it('AC-59.13 names the searched areas when nothing matches, with the email hint', async () => {
    const { server, field, box } = await setup()
    server.answer = () => found()

    typeIn(field, 'xyz')

    expect(await box.findByText('Searched: Employees, Candidates, Sites, H&S documents, Contract templates.')).toBeTruthy()
    expect(box.getByText('To find someone by email, enter the whole address.')).toBeTruthy()
    expect(box.getByRole('status').textContent).toBe('No matches')
    expect(field.getAttribute('aria-expanded')).toBe('false')
  })

  it('AC-59.2 tells a member limited to sites whose people are searched', async () => {
    signInLimited(1)
    const { server, field, box } = await setup('/app/employees')
    server.answer = () => found({ candidates: null, contractTemplates: null })
    expect(box.getByText('You see the people at your sites.')).toBeTruthy()

    typeIn(field, 'mia')

    expect(await box.findByText(/^Searched:/)).toBeTruthy()
    expect(box.queryByText('No sites yet')).toBeNull()
  })

  it('AC-59.2 tells a limited member without any site that none is given yet', async () => {
    signInLimited(0)
    const { server, field, box } = await setup('/app/employees')
    server.answer = () => found({ candidates: null, contractTemplates: null })

    typeIn(field, 'mia')

    expect(await box.findByText('No sites yet')).toBeTruthy()
  })
})
