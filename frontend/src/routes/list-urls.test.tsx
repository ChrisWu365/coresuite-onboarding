import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import type { Candidate } from '@/features/hr/candidates/candidates-api'
import { templateOf as contractTemplateOf } from '@/features/hr/contract-templates/contract-template-fixtures'
import { hsDocumentOf } from '@/features/hr/hs-documents/hs-document-fixtures'
import { ada, grace } from '@/test/candidates'
import { templateOf as emailTemplateOf } from '@/test/email-templates'
import { noor, omar } from '@/test/employees'
import { candidatePage, employeePage } from '@/test/paged'
import { harbour, servePlatform } from '@/test/platform'
import { mockApi, renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'
import { depot, serve } from '@/test/sites'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const lapsed: Candidate = { ...grace, id: 'c-lapsed', fullName: 'Lapsed Link', email: 'lapsed@example.com', stage: 'NeedsYou', linkExpired: true }
const done: Candidate = { ...ada, id: 'c-done', fullName: 'Done Person', email: 'done@example.com', status: 'Active', stage: 'Finished' }

function serveLists(candidates: Candidate[] = [ada, grace, lapsed, done]) {
  const asked: string[] = []
  mockApi((_method, url) => {
    asked.push(url.pathname + url.search)
    if (url.pathname === '/api/admin/candidates') return { status: 200, body: candidatePage(candidates, url) }
    if (url.pathname === '/api/admin/employees') return { status: 200, body: employeePage(url.searchParams.has('task') ? [omar] : [noor, omar], url) }
    if (url.pathname === '/api/admin/sites') return { status: 200, body: [] }
    if (url.pathname.endsWith('/attention-counts')) return { status: 200, body: { candidatesNeedingYou: 2, failedEmails: 0 } }
    return { status: 404 }
  })
  return asked
}

const bodyNames = () => screen.getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('link')[0]!.textContent)
/** The heading with the count beside it. */
const heading = (name: string) => {
  const title = screen.getByRole('heading', { level: 1, name })
  return `${title.textContent}${title.nextElementSibling?.textContent ?? ''}`
}
const tabs = () => within(screen.getByRole('navigation', { name: 'Status filter' }))

describe('candidates list', () => {
  it('AC-47.11 AC-47.15 shows In progress by default, with four counted tabs and the heading count of the selected one', async () => {
    serveLists()
    const router = renderApp('/app/candidates')

    await screen.findByRole('link', { name: 'Ada Lovelace' })
    expect(tabs().getAllByRole('button').map((b) => b.textContent)).toEqual(['In progress 3', 'Needs you 2', 'Waiting on candidate 1', 'Finished 1'])
    expect(heading('Candidates')).toBe('Candidates3')
    fireEvent.click(tabs().getByRole('button', { name: /^Finished/ }))
    await waitFor(() => expect(router.state.location.search).toEqual({ tab: 'finished' }))
    await waitFor(() => expect(bodyNames()).toEqual(['Done Person']))
    expect(heading('Candidates')).toBe('Candidates1')
  })

  it('AC-47.13 reads "Send a new link" for an expired link', async () => {
    serveLists()
    renderApp('/app/candidates?tab=needs-you')
    const row = (await screen.findByRole('link', { name: 'Lapsed Link' })).closest('tr')!
    expect(within(row).getByText('Send a new link')).toBeTruthy()
  })

  it('AC-47.7 names the task filter instead of the tabs, and removes it', async () => {
    serveLists()
    const router = renderApp('/app/candidates?task=link-expired')

    await screen.findByRole('link', { name: 'Lapsed Link' })
    expect(bodyNames()).toEqual(['Lapsed Link'])
    expect(screen.queryByRole('navigation', { name: 'Status filter' })).toBeNull()
    expect(screen.getByText('Onboarding link expired · 1').getAttribute('role')).toBe('status')
    fireEvent.click(screen.getByRole('button', { name: 'Remove filter' }))
    await waitFor(() => expect(router.state.location.search).toEqual({}))
    await waitFor(() => expect(bodyNames()).toHaveLength(3))
  })

  it('AC-47.14 keeps an old status link working as a named filter', async () => {
    serveLists()
    renderApp('/app/candidates?status=PendingReview')
    await screen.findByRole('link', { name: 'Ada Lovelace' })
    expect(screen.getByText('Pending review · 1').getAttribute('role')).toBe('status')
  })

  it('AC-47.7 says when nobody matches any more and offers to remove the filter', async () => {
    serveLists([ada])
    renderApp('/app/candidates?task=link-expired')
    expect(await screen.findByText('Nobody is on this list any more.')).toBeTruthy()
    expect(screen.getAllByRole('button', { name: 'Remove filter' })).toHaveLength(2)
  })

  it('AC-47.7 says the same for a named filter in a company with no candidates', async () => {
    serveLists([])
    renderApp('/app/candidates?task=link-expired')
    expect(await screen.findByText('Nobody is on this list any more.')).toBeTruthy()
    expect(screen.queryByText('No candidates yet')).toBeNull()
  })

  it('AC-47.7 shows the default list for unknown values', async () => {
    serveLists()
    renderApp('/app/candidates?tab=zzz&task=zzz&status=zzz')
    await screen.findByRole('link', { name: 'Ada Lovelace' })
    expect(tabs().getByRole('button', { name: /^In progress/ }).getAttribute('aria-pressed')).toBe('true')
  })

  it('AC-47.17 opens the candidate from a click on the row', async () => {
    serveLists()
    const router = renderApp('/app/candidates')
    const row = (await screen.findByRole('link', { name: 'Ada Lovelace' })).closest('tr')!
    fireEvent.click(within(row).getByText('Engineer'))
    await waitFor(() => expect(router.state.location.pathname).toBe(`/app/candidates/${ada.id}`))
  })
})

describe('AC-47.16 search text', () => {
  const box = () => screen.getByRole<HTMLInputElement>('searchbox', { name: 'Search candidates' })

  it('stays out of the URL, is kept when a row is opened at once, and comes back with Back without a new entry', async () => {
    serveLists()
    const router = renderApp('/app/candidates')
    const link = await screen.findByRole('link', { name: 'Ada Lovelace' })
    const length = router.history.length

    fireEvent.change(box(), { target: { value: 'ada' } })
    // No pause: the field loses focus and the row is clicked straight away.
    fireEvent.blur(box())
    fireEvent.click(within(link.closest('tr')!).getByText('Engineer'))
    await waitFor(() => expect(router.state.location.pathname).toContain(ada.id))
    expect(router.history.length).toBe(length + 1)

    act(() => router.history.back())
    await waitFor(() => expect(box().value).toBe('ada'))
    expect(router.state.location.href).toBe('/app/candidates')
    await waitFor(() => expect(bodyNames()).toEqual(['Ada Lovelace']))
  })

  it('is written at once when the page is unloaded within the pause, and never into the URL', async () => {
    serveLists()
    const router = renderApp('/app/candidates')
    await screen.findByRole('link', { name: 'Ada Lovelace' })
    const flushed = vi.spyOn(router.history, 'flush')

    fireEvent.change(box(), { target: { value: 'ada' } })
    fireEvent(window, new Event('beforeunload'))
    // No waiting: nothing runs after the unload event.
    expect(router.history.location.state).toMatchObject({ search: 'ada' })
    expect(router.history.location.href).toBe('/app/candidates')
    expect(flushed).toHaveBeenCalled()
  })

  it('is written into the history entry after a pause, and survives a tab change', async () => {
    serveLists()
    const router = renderApp('/app/candidates')
    await screen.findByRole('link', { name: 'Ada Lovelace' })

    fireEvent.change(box(), { target: { value: 'grace' } })
    await waitFor(() => expect(router.history.location.state).toMatchObject({ search: 'grace' }))
    fireEvent.click(tabs().getByRole('button', { name: /^Waiting/ }))
    await waitFor(() => expect(router.state.location.search).toEqual({ tab: 'waiting' }))
    expect(box().value).toBe('grace')
    expect(router.history.location.state).toMatchObject({ search: 'grace' })
    await waitFor(() => expect(heading('Candidates')).toBe('Candidates1'))
  })
})

describe('employees list', () => {
  it.each([
    ['visa-expired', 'VisaExpired', 'Visa expired'],
    ['visa-expires-soon', 'VisaExpiresSoon', 'Visa expires within 90 days'], // AC-56.11
    ['right-to-work-missing', 'RightToWorkMissing', 'Right to work not recorded'], // AC-56.16
    ['last-day-passed', 'LastDayPassed', 'Last day has passed'],
    ['contract-unsigned', 'ContractsAwaitingSignature', 'Contract awaiting signature'],
    ['hs-outstanding', 'HsOutstanding', 'H&S acknowledgement outstanding'],
  ])('AC-47.5 ?task=%s lists what the server counts for %s, named, without the site filter', async (slug, task, name) => {
    const asked = serveLists()
    const router = renderApp(`/app/employees?task=${slug}&status=Inactive`)

    await screen.findByRole('link', { name: 'Omar Said' })
    expect(asked).toContain(`/api/admin/employees?task=${task}`)
    expect(bodyNames()).toEqual(['Omar Said'])
    expect(screen.getByText(`${name} · 1`).getAttribute('role')).toBe('status')
    expect(screen.queryByRole('combobox', { name: 'Filter by site' })).toBeNull()
    expect(heading('Employees')).toBe('Employees1')
    fireEvent.click(screen.getByRole('button', { name: 'Remove filter' }))
    await waitFor(() => expect(router.state.location.search).toEqual({}))
    expect(await screen.findByRole('link', { name: 'Noor Khan' })).toBeTruthy()
  })

  // Visa needs `sensitive_data.read`, the contract `contracts.read`, H&S `hs.read`.
  it.each(['visa-expired', 'visa-expires-soon', 'contract-unsigned', 'hs-outstanding'])('AC-47.10 without its permission ?task=%s shows the default list and asks for no filter', async (slug) => {
    signInAs('Member', ['employees.read'])
    const asked = serveLists()
    renderApp(`/app/employees?task=${slug}`)

    await screen.findByRole('link', { name: 'Noor Khan' })
    expect(screen.queryByRole('button', { name: 'Remove filter' })).toBeNull()
    expect(asked.filter((url) => url.includes('task='))).toEqual([])
  })

  it('AC-47.15 the heading count is the selected tab, under the same search', async () => {
    serveLists()
    renderApp('/app/employees?status=OnboardingInProgress')
    await screen.findByRole('link', { name: 'Noor Khan' })
    expect(heading('Employees')).toBe('Employees2')
    fireEvent.change(screen.getByRole('searchbox', { name: 'Search employees' }), { target: { value: 'omar' } })
    await waitFor(() => expect(heading('Employees')).toBe('Employees1'))
  })
})

describe('sites list', () => {
  it('AC-47.16 AC-47.19 keeps "Show inactive" in the URL and offers only Edit on a row', async () => {
    serve([depot])
    const router = renderApp('/app/sites')
    await screen.findByRole('link', { name: depot.name })
    expect(screen.queryByRole('button', { name: /^(Deactivate|Activate|Reactivate)/ })).toBeNull()
    fireEvent.click(screen.getByRole('switch', { name: 'Show inactive' }))
    await waitFor(() => expect(router.state.location.search).toEqual({ inactive: true }))
  })

  it('AC-47.17 opens the site from a click on the row, but Edit opens only its form', async () => {
    serve([depot])
    const router = renderApp('/app/sites')
    await screen.findByRole('link', { name: depot.name })
    fireEvent.click(screen.getByRole('button', { name: `Edit ${depot.name}` }))
    expect(await screen.findByRole('dialog', { name: 'Edit site' })).toBeTruthy()
    expect(router.state.location.pathname).toBe('/app/sites')
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    fireEvent.click(screen.getByRole('cell', { name: depot.address }))
    await waitFor(() => expect(router.state.location.pathname).toBe(`/app/sites/${depot.id}`))
  })
})

describe('AC-47.17 row click in the other lists', () => {
  const listOf = (body: unknown) => () => mockApi(() => ({ status: 200, body: [body] }))
  // The cell clicked holds no link and no button, so only the row can open the page.
  it.each([
    ['/app/contracts', listOf(contractTemplateOf()), 'v2', `/app/contracts/${contractTemplateOf().id}`],
    ['/app/hs-documents', listOf(hsDocumentOf()), 'v2', `/app/hs-documents/${hsDocumentOf().id}`],
    ['/app/email-templates', listOf(emailTemplateOf()), 'Please complete your candidate details', '/app/email-templates/Invitation'],
    ['/platform', () => servePlatform({ companies: [harbour] }), '5', `/platform/${harbour.id}`],
  ])('%s opens the record from a click on the row', async (address, serveList, cell, path) => {
    serveList()
    const router = renderApp(address)
    fireEvent.click(await screen.findByRole('cell', { name: cell }))
    await waitFor(() => expect(router.state.location.pathname).toBe(path))
  })
})
