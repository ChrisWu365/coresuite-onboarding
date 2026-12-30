import { act, cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setActiveTenant } from '@/api/me-api'
import { listSites } from '@/api/sites-list-api'
import { getAccessToken } from '@/auth/userManager'
import { serveAccess } from '@/test/access-version'
import { noor, omar } from '@/test/employees'
import { renderApp } from '@/test/render-app'
import { depot } from '@/test/sites'

vi.mock('@/auth/userManager')

const notice = 'You see the people at your sites'

let server: ReturnType<typeof serveAccess>['server']
let count: ReturnType<typeof serveAccess>['count']
let meReads: ReturnType<typeof serveAccess>['meReads']

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  ;({ server, count, meReads } = serveAccess())
})

afterEach(() => {
  vi.useRealTimers()
  setActiveTenant(null)
  vi.restoreAllMocks()
})

/** Any request of any page; its answer carries the version the server has now. */
const anyRequest = () => act(async () => void (await listSites(false)))
const settle = () => act(() => new Promise<void>((resolve) => setTimeout(resolve, 50)))

async function openList() {
  renderApp('/app/employees')
  await screen.findByRole('link', { name: omar.fullName })
  await settle()
}

/** Moves the clock past the calm period that follows a re-read. */
function later() {
  const real = Date.now.bind(Date)
  vi.spyOn(Date, 'now').mockImplementation(() => real() + 60_000)
}

/** Lets the test end a calm period by hand; the clock still runs for everything else. */
const controlTimers = () => void vi.useFakeTimers({ shouldAdvanceTime: true })
const wait = (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms))

describe('AC-55.25 AC-55.18 the first answer after a change of access', () => {
  it('AC-55.18 limits the open employee list without any 403', async () => {
    await openList()
    Object.assign(server, { version: 'v2', limited: true, hidden: true })

    fireEvent.click(screen.getByRole('button', { name: /^Active/ }))

    expect(await screen.findByRole('status', { name: notice })).toBeTruthy()
    await waitFor(() => expect(screen.queryByRole('link', { name: noor.fullName })).toBeNull())
    expect(screen.queryByRole('link', { name: 'Import employees' })).toBeNull()
    expect(meReads()).toBe(2)
  })

  it('AC-55.25 gives everything back when the limit is removed', async () => {
    Object.assign(server, { limited: true, hidden: true })
    await openList()
    expect(screen.getByRole('status', { name: notice })).toBeTruthy()
    Object.assign(server, { version: 'v2', limited: false, hidden: false })

    await anyRequest()

    expect(await screen.findByRole('link', { name: noor.fullName })).toBeTruthy()
    expect(screen.queryByRole('status', { name: notice })).toBeNull()
  })

  it('AC-55.18 reads the list again when one site is swapped for another', async () => {
    Object.assign(server, { limited: true })
    await openList()
    Object.assign(server, { version: 'v2', hidden: true })

    await anyRequest()

    await waitFor(() => expect(screen.queryByRole('link', { name: noor.fullName })).toBeNull())
    expect(screen.getByRole('link', { name: omar.fullName })).toBeTruthy()
  })

  it('AC-55.25 follows a changed role', async () => {
    await openList()
    expect(screen.getByRole('link', { name: 'Import employees' })).toBeTruthy()
    Object.assign(server, { version: 'v2', admin: false })

    await anyRequest()

    await waitFor(() => expect(screen.queryByRole('link', { name: 'Import employees' })).toBeNull())
  })

  it('AC-55.25 reads `me` once for several answers at the same time', async () => {
    await openList()
    Object.assign(server, { version: 'v2' })

    await act(async () => void (await Promise.all([listSites(false), listSites(false), listSites(false)])))
    await settle()

    expect(meReads()).toBe(2)
  })
})

describe('AC-55.25 answers that do not agree', () => {
  it('ignores an old answer that arrives just after `me` was read, and drops nothing for it later', async () => {
    await openList()
    server.version = 'v2'
    await anyRequest()
    await settle()
    const lists = count('/api/admin/employees')

    server.header = 'v1'
    await anyRequest()
    later()
    await anyRequest()
    await settle()

    expect(meReads()).toBe(3)
    expect(count('/api/admin/employees')).toBe(lists)
  })

  it('does not loop when the values never agree', async () => {
    server.header = 'other'
    await openList()
    await anyRequest()
    await settle()

    expect(meReads()).toBe(2)
    expect(count('/api/admin/employees')).toBe(1)
  })

  it('notices a second change inside the calm period when the period ends, without another request', async () => {
    await openList()
    controlTimers()
    server.version = 'v2'
    await anyRequest()
    await wait(100)
    Object.assign(server, { version: 'v3', hidden: true })
    await anyRequest()
    await anyRequest()
    expect(meReads()).toBe(2)

    await wait(5000)

    await waitFor(() => expect(screen.queryByRole('link', { name: noor.fullName })).toBeNull())
    await wait(30_000)
    expect(meReads()).toBe(3)
  })

  it('reads `me` for one value that never agrees only once', async () => {
    await openList()
    controlTimers()
    server.header = 'other'
    await anyRequest()
    await wait(6000)
    await anyRequest()
    await wait(30_000)
    expect(meReads()).toBe(2)

    server.header = 'another'
    await anyRequest()
    await wait(100)

    expect(meReads()).toBe(3)
  })

  it('hears the same value again once an answer has agreed in between', async () => {
    await openList()
    controlTimers()
    server.header = 'v0'
    await anyRequest()
    await wait(6000)
    server.header = undefined
    await anyRequest()
    Object.assign(server, { version: 'v0' })
    later()

    await anyRequest()
    await wait(100)

    expect(meReads()).toBe(3)
  })

  it('forgets what it was waiting to compare when the app is closed', async () => {
    await openList()
    controlTimers()
    server.version = 'v2'
    await anyRequest()
    await wait(100)
    server.version = 'v3'
    await anyRequest()

    cleanup()
    await wait(30_000)

    expect(meReads()).toBe(2)
  })

  it('keeps the page when `me` cannot be read, and tries again on a later answer', async () => {
    await openList()
    Object.assign(server, { version: 'v2', limited: true, meFails: true })
    await anyRequest()
    await settle()
    expect(screen.getByRole('link', { name: noor.fullName })).toBeTruthy()
    server.meFails = false

    later()
    await anyRequest()

    expect(await screen.findByRole('status', { name: notice })).toBeTruthy()
  })
})

describe('AC-55.25 what a change of access leaves alone', () => {
  it('keeps an open form with its typed input while the page behind it is read again', async () => {
    const detail = `/api/admin/sites/${depot.id}`
    renderApp(`/app/sites/${depot.id}`)
    fireEvent.click(await screen.findByRole('button', { name: 'Edit site' }))
    const name = () => within(screen.getByRole('dialog', { name: 'Edit site' })).getByLabelText<HTMLInputElement>('Name')
    await screen.findByRole('dialog', { name: 'Edit site' })
    fireEvent.change(name(), { target: { value: 'Half typed' } })
    server.version = 'v2'

    await anyRequest()

    await waitFor(() => expect(count(detail)).toBe(2))
    await settle()
    expect(name().value).toBe('Half typed')
  })
})
