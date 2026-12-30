import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { ana, found, key, mia, openBox, serveSearch, typeIn, yard } from '@/test/search'

vi.mock('@/auth/userManager')

beforeEach(() => vi.mocked(getAccessToken).mockResolvedValue('token-123'))

const many = () =>
  found({
    employees: { items: [mia], current: 6, past: 1 },
    candidates: { items: [ana], current: 1, past: 2 },
    sites: { items: [yard], current: 1, past: 1 },
    hsDocuments: { items: [{ id: '44444444-4444-4444-8444-444444444444', title: 'Manual handling', isActive: true }], current: 6, past: 0 },
    contractTemplates: { items: [{ id: '55555555-5555-4555-8555-555555555555', title: 'Standard agreement', isActive: true }], current: 6, past: 0 },
  })

async function search(path = '/app', text = 'driver') {
  const api = serveSearch()
  api.server.answer = many
  const router = renderApp(path)
  const opened = await openBox()
  typeIn(opened.field, text)
  await opened.box.findByRole('option', { name: /Mia Chen/ })
  return { ...api, router, ...opened }
}

const closed = () => waitFor(() => expect(screen.queryByRole('dialog', { name: 'Search' })).toBeNull())

describe('leaving the box', () => {
  it.each([
    ['Show 6 current employees', '/app/employees', {}, 'driver'],
    ['Show 1 former employee', '/app/employees', { status: 'Inactive' }, 'driver'],
    ['Show 1 candidate in progress', '/app/candidates', {}, 'driver'],
    ['Show 2 finished candidates', '/app/candidates', { tab: 'finished' }, 'driver'],
    ['Show 2 sites', '/app/sites', { inactive: true }, 'driver'],
    ['1 of 6 shown. Open all H&S documents', '/app/hs-documents', {}, undefined],
    ['1 of 6 shown. Open all contract templates', '/app/contracts', {}, undefined],
  ])('AC-59.8 "%s" opens its list', async (name, path, query, text) => {
    const { box, router } = await search()
    const link = box.getByRole('option', { name })
    expect(link.getAttribute('href')).toBeNull()

    fireEvent.click(link)

    await waitFor(() => expect(router.state.location.pathname).toBe(path))
    expect(router.state.location.search).toEqual(query)
    expect(router.state.location.state.search).toBe(text)
    await closed()
  })

  it('AC-59.9 keeps the text out of the address, the title and every result link', async () => {
    const { box, router, dialog } = await search('/app', 'secretname')
    const links = within(dialog).getAllByRole('option').map((option) => option.getAttribute('href') ?? '')

    fireEvent.click(box.getByRole('option', { name: 'Show 6 current employees' }))

    await closed()
    expect([...links, router.state.location.href, document.title].join(' ')).not.toContain('secretname')
  })

  it('AC-59.9 leaves no text in the history entry of the page behind', async () => {
    const { box, router } = await search('/app/sites', 'secretname')
    fireEvent.click(box.getByRole('option', { name: 'Show 6 current employees' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/app/employees'))

    act(() => router.history.back())

    await waitFor(() => expect(router.state.location.pathname).toBe('/app/sites'))
    expect(router.state.location.state.search).toBeUndefined()
  })

  it('AC-59.8 replaces the text, tab and page of a list that is already open', async () => {
    const { box, router } = await search('/app/employees?status=Inactive&page=2')

    fireEvent.click(box.getByRole('option', { name: 'Show 6 current employees' }))

    await waitFor(() => expect(router.state.location.search).toEqual({}))
    await waitFor(() => expect(screen.getByRole<HTMLInputElement>('searchbox').value).toBe('driver'))
  })

  it('AC-59.3 shows name, position and status, and opens a record by a real link', async () => {
    const { box, router } = await search()
    const result = box.getByRole('option', { name: /Mia Chen/ })
    expect(result.textContent).toBe('Mia ChenForklift driverActive')
    expect(result.getAttribute('href')).toBe('/app/employees/11111111-1111-4111-8111-111111111111')

    fireEvent.click(result)

    await waitFor(() => expect(router.state.location.pathname).toBe('/app/employees/11111111-1111-4111-8111-111111111111'))
    await closed()
  })

  it('AC-59.16 leaves a Ctrl click to the browser', async () => {
    const { box, router } = await search()

    fireEvent.click(box.getByRole('option', { name: /Mia Chen/ }), { ctrlKey: true })

    expect(screen.getByRole('dialog', { name: 'Search' })).toBeTruthy()
    expect(router.state.location.pathname).toBe('/app')
  })

  it('AC-59.18 asks before leaving an unsaved form: Keep editing stays, Discard changes goes', async () => {
    const api = serveSearch()
    const router = renderApp('/app/email-templates/Invitation')
    const subject = await screen.findByLabelText<HTMLInputElement>('Subject')
    fireEvent.change(subject, { target: { value: 'Welcome aboard' } })
    const open = async () => {
      subject.focus()
      fireEvent.keyDown(document.body, { key: '/', ctrlKey: true })
      const field = await screen.findByRole<HTMLInputElement>('combobox', { name: /^Search/ })
      typeIn(field, 'mia')
      await screen.findByRole('option', { name: /Mia Chen/ })
      key(field, 'Enter')
    }

    await open()
    fireEvent.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Keep editing' }))

    await waitFor(() => expect(screen.queryByRole('alertdialog')).toBeNull())
    expect(router.state.location.pathname).toBe('/app/email-templates/Invitation')
    expect(subject.value).toBe('Welcome aboard')
    await waitFor(() => expect(document.activeElement).toBe(subject))
    await open()
    fireEvent.click(within(await screen.findByRole('alertdialog')).getByRole('button', { name: 'Discard changes' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/app/employees/11111111-1111-4111-8111-111111111111'))
    expect(api.requests.length).toBeGreaterThan(0)
  })
})
