import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import {
  answer,
  dialog,
  held,
  openActivation,
  openActivationOfAll,
  press,
  readyPeople,
  region,
  serveActivation,
  type Post,
} from '@/test/activation'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const text = () => screen.getByRole('dialog').textContent

async function checked(server = serveActivation()) {
  renderApp('/app/candidates')
  await openActivation()
  await dialog().findByRole('button', { name: 'Activate 3 people' })
  return server
}

/** Runs into a lost connection and leaves "Check again" to press. */
async function lost() {
  const server = await checked()
  server.post = () => 'offline'
  press('Activate 3 people')
  await dialog().findByRole('button', { name: 'Check again' })
  return server
}

describe('the second click of a double click', () => {
  it('AC-62.12 does not stop the run that the first one started', async () => {
    const server = await checked()
    const reply = held<ReturnType<typeof answer>>()
    server.post = () => reply.promise
    fireEvent.click(dialog().getByRole('button', { name: 'Activate 3 people' }), { detail: 1 })
    fireEvent.click(dialog().getByRole('button', { name: 'Stop' }), { detail: 2 })
    expect(dialog().queryByRole('button', { name: 'Stopping…' })).toBeNull()
  })

  it('AC-62.14 does not close the check that "Check again" started; a press after 500 ms does', async () => {
    const server = await lost()
    const reply = held<ReturnType<typeof answer>>()
    server.post = () => reply.promise
    const again = dialog().getByRole('button', { name: 'Check again' })
    const overlay = document.querySelector<HTMLElement>('[data-slot="dialog-overlay"]')!
    let now = Date.now()
    const clock = vi.spyOn(Date, 'now').mockImplementation(() => now)
    const beside = async () => {
      fireEvent.pointerDown(overlay)
      fireEvent.click(overlay)
      await act(() => new Promise<void>((resolve) => setTimeout(resolve, 10)))
    }
    fireEvent.click(again, { detail: 1 })
    fireEvent.click(dialog().getByRole('button', { name: 'Close' }), { detail: 2 })
    await beside()
    expect(screen.queryByRole('dialog')).not.toBeNull()
    now += 600
    await beside()
    expect(screen.queryByRole('dialog')).toBeNull()
    clock.mockRestore()
  })
})

describe('checking again after a run', () => {
  it('AC-62.14 AC-62.15 keeps the report when the check fails, and says only that the check failed', async () => {
    const server = await lost()
    server.post = () => 'offline'
    press('Check again')
    await dialog().findByRole('button', { name: 'Try again' })
    expect(text()).toContain('We could not check again')
    expect(text()).toContain('The people below are as before. Try again.')
    expect(text()).toContain('Result unknown for 3 people')
    expect(text()).not.toContain('Nobody')
  })

  it('AC-62.13 AC-62.14 those activated in either run leave the selection, and the first are named apart', async () => {
    const server = serveActivation(readyPeople(60))
    renderApp('/app/candidates')
    await openActivationOfAll(60)
    let parts = 0
    server.post = (post: Post) => (++parts === 1 ? answer(post.candidateIds) : 'offline')
    press('Activate 60 people')
    await dialog().findByRole('button', { name: 'Check again' })

    const first = Object.fromEntries(server.posts[1]!.candidateIds.map((id) => [id, 'AlreadyActivated' as const]))
    server.post = (post) => answer(post.candidateIds, first)
    press('Check again')
    await dialog().findByRole('button', { name: 'Activate 35 people' })
    expect(text()).toContain('25 people are already activated')
    expect(text()).not.toContain('will not be activated')
    press('Activate 35 people')
    await dialog().findByRole('button', { name: 'Done' })
    expect(text()).toContain('25 people were already activated')
    press('Done')
    await waitFor(() => expect(region()).toBeNull())
  })

  it('AC-62.13 offers the employee list when everybody had been activated already', async () => {
    const server = await lost()
    server.post = (post) => answer(post.candidateIds, Object.fromEntries(post.candidateIds.map((id) => [id, 'AlreadyActivated' as const])))
    press('Check again')
    await waitFor(() => expect(text()).toContain('There is nobody to activate.'))
    expect(text()).toContain('3 people are already activated')
    expect(dialog().getByRole('link', { name: 'Go to employees' })).toBeTruthy()
    // A run has reported: there is nothing left to cancel.
    expect(dialog().getByRole('button', { name: 'Close' })).toBeTruthy()
    expect(dialog().queryByRole('button', { name: 'Cancel' })).toBeNull()
  })

  it('AC-62.13 the result links to the employees when the others were activated meanwhile', async () => {
    const server = await checked()
    server.post = (post) => answer(post.candidateIds, Object.fromEntries(post.candidateIds.map((id) => [id, 'AlreadyActivated' as const])))
    press('Activate 3 people')
    await dialog().findByRole('button', { name: 'Done' })
    expect(dialog().getByRole('status').textContent).toBe('Nobody was activated.')
    expect(dialog().getByRole('link', { name: 'Go to employees' })).toBeTruthy()
  })
})

describe('the words of the check and the result', () => {
  it('AC-62.6 speaks of one person in the singular', async () => {
    const server = serveActivation(readyPeople(1))
    renderApp('/app/candidates')
    await openActivation()
    await dialog().findByRole('button', { name: 'Activate 1 person' })
    expect(text()).toContain('They become an active employee.')
    expect(text()).toContain('move to the employee.')
    expect(server.posts).toHaveLength(1)
  })

  it('AC-62.15 does not add "Nobody else" to "Nobody was activated"', async () => {
    const server = await checked()
    server.post = () => ({ status: 403, body: { title: 'Forbidden', reason: 'permission_denied' } })
    press('Activate 3 people')
    await dialog().findByRole('button', { name: 'Done' })
    expect(text()).toContain('Nobody was activated.')
    expect(text()).not.toContain('Nobody else')
  })
})
