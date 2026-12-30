import { QueryClient } from '@tanstack/react-query'
import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import {
  candidatesQueryKey,
  dashboardQueryKey,
  emailOutboxPrefix,
  employeesQueryKey,
  hsDocumentsQueryKey,
  nextToActivateKey,
} from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import { answer, dialog, held, openActivation, openActivationOfAll, press, readyPeople, region, rowBox, serveActivation, type Post } from '@/test/activation'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const text = () => screen.getByRole('dialog').textContent
const closed = () => waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())

async function checked(server: ReturnType<typeof serveActivation>, button: RegExp = /^Activate \d/) {
  renderApp('/app/candidates')
  await openActivation()
  await dialog().findByRole('button', { name: button })
  return server
}

describe('the check', () => {
  it('AC-62.6 AC-62.18 opens with "Checking…", focused on its body, then names everybody and saves nothing', async () => {
    const server = serveActivation()
    const reply = held<ReturnType<typeof answer>>()
    server.post = () => reply.promise
    renderApp('/app/candidates')
    await openActivation()
    expect(dialog().getByRole('status').textContent).toBe('Checking…')
    expect(document.activeElement?.textContent).toContain('Checking…')
    expect(document.activeElement?.tagName).toBe('DIV')

    reply.release(answer(['ready-001', 'ready-002', 'ready-003'], { 'ready-003': 'VisaExpired' }, 1))
    await dialog().findByRole('button', { name: 'Activate 2 people' })
    expect(document.activeElement?.tagName).toBe('DIV')
    expect(text()).toContain('2 people will be activated.')
    expect(text()).toContain('1 person gets one email with a link')
    expect(text()).toContain('This cannot be undone')
    expect(text()).toContain('This check does not look at the documents.')
    expect(text()).toContain('1 person will not be activated')
    expect(text()).toContain('Their work visa has expired')
    expect(server.posts).toEqual([{ candidateIds: ['ready-001', 'ready-002', 'ready-003'], validateOnly: true }])
  })

  it('AC-62.7 AC-62.8 has no button with nobody left, and Cancel keeps those who are ready', async () => {
    const server = serveActivation()
    server.post = (post) => answer(post.candidateIds, { 'ready-001': 'EmailTaken', 'ready-002': 'NotReady', 'ready-003': 'NotFound' })
    renderApp('/app/candidates')
    await openActivation()
    await waitFor(() => expect(text()).toContain('There is nobody to activate.'))
    expect(dialog().queryByRole('button', { name: /^Activate/ })).toBeNull()
    expect(text()).toContain('An employee with this email already exists')
    expect(text()).toContain('Unknown person')

    press('Cancel')
    await closed()
    expect(rowBox('Ready 001').checked).toBe(true)
    expect(rowBox('Ready 002').checked).toBe(false)
    expect(rowBox('Ready 003').checked).toBe(false)
  })

  it('AC-62.8 gives the reason for the second person with one email address', async () => {
    const server = serveActivation()
    server.post = (post) => answer(post.candidateIds, { 'ready-002': 'SameEmail', 'ready-003': 'AlreadyRehired' })
    await checked(server)
    expect(text()).toContain('Has the same email as another selected person')
    expect(text()).toContain('Their former employment has already been continued')
  })

  it('AC-62.6 AC-53.19 says that over 80 emails may follow on later days', async () => {
    const server = serveActivation()
    server.post = (post) => answer(post.candidateIds, {}, 81)
    await checked(server)
    expect(text()).toContain('the rest go out on the following days')
  })

  it('AC-62.13 Cancel after the check keeps everybody ready', async () => {
    await checked(serveActivation())
    press('Cancel')
    await closed()
    for (const name of ['Ready 001', 'Ready 002', 'Ready 003']) expect(rowBox(name).checked).toBe(true)
  })

  it('AC-62.15 shows the refusal of a check', async () => {
    const server = serveActivation()
    server.post = () => ({ status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } })
    renderApp('/app/candidates')
    await openActivation()
    expect((await dialog().findByRole('alert')).textContent).toContain('You do not have permission to do this.')
  })
})

describe('the run', () => {
  const activations = (posts: Post[]) => posts.filter((post) => !post.validateOnly)

  it('AC-62.9 AC-62.13 sends only those named as will be activated, once on a double click, and names everybody', async () => {
    const server = serveActivation()
    server.post = (post) => answer(post.candidateIds, { 'ready-002': 'AlreadyActivated' })
    await checked(server)
    const confirm = dialog().getByRole('button', { name: 'Activate 2 people' })
    // Both inside one `act`, so that nothing is drawn between them: only the run's own guard stops the second.
    act(() => {
      fireEvent.click(confirm)
      fireEvent.click(confirm)
    })
    await dialog().findByRole('button', { name: 'Done' })
    expect(activations(server.posts)).toEqual([{ candidateIds: ['ready-001', 'ready-003'], validateOnly: false }])
    expect(text()).toContain('2 people were activated.')
    expect(text()).toContain('1 person was already activated')
    expect(text()).not.toContain('not activated')
    expect(text()).toContain('Show the 2 people activated')
    expect(dialog().getByRole('link', { name: 'Go to employees' })).toBeTruthy()
    expect(dialog().queryByRole('button', { name: 'Check again' })).toBeNull()

    press('Done')
    await closed()
    // Nobody is selected any more, so the bar is gone and the list has the focus.
    expect(region()).toBeNull()
    expect(document.activeElement).not.toBe(document.body)
  })

  it('AC-62.12 shows the progress, cannot be closed, and Stop ends after the part in work', async () => {
    const server = serveActivation(readyPeople(60))
    renderApp('/app/candidates')
    await openActivationOfAll(60)
    const reply = held<ReturnType<typeof answer>>()
    server.post = () => reply.promise
    press('Activate 60 people')
    await waitFor(() => expect(activations(server.posts)).toHaveLength(1))
    expect(dialog().getByRole('status').textContent).toBe('0 of 60 done')
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    expect(screen.getByRole('dialog')).toBeTruthy()

    press('Stop')
    const stopping = dialog().getByRole<HTMLButtonElement>('button', { name: 'Stopping…' })
    // Still focusable, and said aloud.
    expect(stopping.disabled).toBe(false)
    expect(stopping.getAttribute('aria-disabled')).toBe('true')
    expect(dialog().getByRole('status').textContent).toContain('Stopping…')
    fireEvent.click(stopping)
    await act(() => Promise.resolve(reply.release(answer(activations(server.posts)[0]!.candidateIds))))
    await dialog().findByRole('button', { name: 'Done' })
    expect(activations(server.posts)).toHaveLength(1)
    expect(text()).toContain('You stopped the activation')
    expect(text()).toContain('35 people were not tried')

    press('Done')
    await closed()
    expect(screen.getByRole('region', { name: 'Selection' }).textContent).toContain('35 people selected')
  })

  it('AC-62.14 says what is known when the connection is lost, and checks everybody again', async () => {
    const server = serveActivation()
    await checked(server)
    server.post = () => 'offline'
    press('Activate 3 people')
    await dialog().findByRole('button', { name: 'Check again' })
    expect(text()).toContain('We could not confirm the result')
    expect(text()).toContain('Nobody is known to be activated by this run.')
    expect(text()).toContain('Result unknown for 3 people')

    server.post = (post) => answer(post.candidateIds, { 'ready-001': 'AlreadyActivated' })
    press('Check again')
    await dialog().findByRole('button', { name: 'Activate 2 people' })
    expect(server.posts.at(-1)).toEqual({ candidateIds: ['ready-001', 'ready-002', 'ready-003'], validateOnly: true })
  })

  it('AC-62.11 offers "Check again" when somebody is busy', async () => {
    const server = serveActivation()
    await checked(server)
    server.post = (post) => answer(post.candidateIds, { 'ready-002': 'Busy', 'ready-003': 'Failed' })
    press('Activate 3 people')
    await dialog().findByRole('button', { name: 'Check again' })
    expect(text()).toContain('Somebody else is working with this record')
    expect(text()).toContain('Something went wrong; nothing was saved')
  })

  it('AC-62.15 keeps the answer on screen when the permission is taken away', async () => {
    const server = serveActivation()
    await checked(server)
    server.post = () => {
      signInAs('Member', ['candidates.read'])
      return { status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } }
    }
    press('Activate 3 people')
    await dialog().findByRole('button', { name: 'Done' })
    expect(text()).toContain('You do not have permission to do this.')
    expect(text()).toContain('3 people were not tried')
    await waitFor(() => expect(screen.queryByRole('checkbox', { hidden: true })).toBeNull())
    expect(screen.getByRole('dialog')).toBeTruthy()
  })

  it('AC-62.13 offers no way to the employee list to a member who may not open it', async () => {
    signInAs('Member', ['candidates.read', 'candidates.manage', 'sensitive_data.read'])
    await checked(serveActivation())
    press('Activate 3 people')
    await dialog().findByRole('button', { name: 'Done' })
    expect(dialog().queryByRole('link', { name: 'Go to employees' })).toBeNull()
  })

  it('AC-62.13 reads the candidates, employees, dashboard and email log again', async () => {
    const invalidate = vi.spyOn(QueryClient.prototype, 'invalidateQueries')
    const server = serveActivation()
    await checked(server)
    const before = server.gets.filter((get) => get.startsWith('/api/admin/candidates?')).length
    press('Activate 3 people')
    await dialog().findByRole('button', { name: 'Done' })
    await waitFor(() => expect(server.gets.filter((get) => get.startsWith('/api/admin/candidates?')).length).toBeGreaterThan(before))
    const read = invalidate.mock.calls.map(([filters]) => filters?.queryKey)
    for (const key of [candidatesQueryKey, employeesQueryKey, dashboardQueryKey, emailOutboxPrefix, hsDocumentsQueryKey, nextToActivateKey]) {
      expect(read).toContainEqual(key)
    }
    invalidate.mockRestore()
  })
})
