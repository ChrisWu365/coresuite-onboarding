import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { expect, vi } from 'vitest'
import type { components } from '@/api/schema'
import type { Candidate } from '@/features/hr/candidates/candidates-api'
import { ada } from './candidates'
import { candidatePage, emptyBody } from './paged'
import { mockApi } from './render-app'

export type Outcome = components['schemas']['ActivationOutcome']
type Person = components['schemas']['BulkActivationPerson']
type Reply = { status: number; body?: unknown }
export type Post = { candidateIds: string[]; validateOnly: boolean }

export const readyPeople = (count: number): Candidate[] =>
  Array.from({ length: count }, (_, i) => ({
    ...ada,
    id: `ready-${String(i + 1).padStart(3, '0')}`,
    fullName: `Ready ${String(i + 1).padStart(3, '0')}`,
    email: `ready${i + 1}@example.com`,
    status: 'ReadyForActivation',
  }))

/** The answer for the ids sent: `outcomes` names who is not `Done`. */
export function answer(ids: string[], outcomes: Record<string, Outcome> = {}, emails?: number): Reply {
  const people: Person[] = ids.map((id) => {
    const outcome = outcomes[id] ?? 'Done'
    return { candidateId: id, fullName: outcome === 'NotFound' ? null : id.replace('ready-', 'Ready '), outcome }
  })
  const doneCount = people.filter((p) => p.outcome === 'Done').length
  return { status: 200, body: { doneCount, emailCount: emails ?? doneCount, people } }
}

/** The candidate list, the ids of the ready people and the bulk activation. Change the fields to answer differently. */
export function serveActivation(candidates: Candidate[] = readyPeople(3)) {
  const server = {
    candidates,
    idsReply: undefined as Reply | undefined,
    /** Answers a bulk POST; 'offline' fails like a lost connection. A promise holds the answer back. */
    post: ((post: Post) => answer(post.candidateIds)) as (post: Post) => Reply | 'offline' | Promise<Reply | 'offline'>,
    posts: [] as Post[],
    gets: [] as string[],
  }
  mockApi((method, url) => {
    server.gets.push(url.pathname + url.search)
    const ready = (from: URL) => server.candidates.filter((c) => c.status === 'ReadyForActivation' && c.fullName.includes(from.searchParams.get('search') ?? ''))
    if (url.pathname === '/api/admin/candidates/ready-ids') {
      const ids = ready(url).map((c) => c.id)
      return server.idsReply ?? { status: 200, body: { ids: ids.slice(0, 500), totalCount: ids.length } }
    }
    if (url.pathname === '/api/admin/candidates' && method === 'GET') {
      const page = candidatePage(server.candidates, url)
      return { status: 200, body: { ...page, counts: { ...page.counts, readyToActivate: ready(url).length } } }
    }
    return { status: 200, body: emptyBody(url.pathname) }
  })
  // The POST is answered apart, so that an answer can be held back.
  const read = vi.mocked(fetch).getMockImplementation()!
  vi.mocked(fetch).mockImplementation(async (input, init) => {
    const request = input as Request
    if (request.method !== 'POST') return read(input, init)
    const post = (await request.clone().json()) as Post
    server.posts.push(post)
    const reply = await server.post(post)
    if (reply === 'offline') throw new TypeError('Failed to fetch')
    return new Response(JSON.stringify(reply.body), { status: reply.status, headers: { 'Content-Type': 'application/json' } })
  })
  return server
}

/** A promise a test settles itself, to hold an answer back. */
export function held<T>() {
  let release!: (value: T) => void
  const promise = new Promise<T>((resolve) => (release = resolve))
  return { promise, release }
}

export const headerBox = () => screen.getByRole<HTMLInputElement>('checkbox', { name: 'Select everyone on this page who is ready to activate' })
export const rowBox = (name: string) => screen.getByRole<HTMLInputElement>('checkbox', { name: `Select ${name}` })
export const region = () => screen.queryByRole('region', { name: 'Selection' })
export const bar = () => within(screen.getByRole('region', { name: 'Selection' }))
export const dialog = () => within(screen.getByRole('dialog'))
export const press = (name: string | RegExp) => fireEvent.click(dialog().getByRole('button', { name }))

/** Waits for the list, ticks the whole page and presses "Activate" in the bar. */
export async function openActivation() {
  await screen.findByText('Ready 001')
  fireEvent.click(headerBox())
  fireEvent.click(bar().getByRole('button', { name: 'Activate' }))
}

/** On a candidate list of more than one page: ticks the page, then everybody ready, and opens the check. */
export async function openActivationOfAll(count: number) {
  await screen.findByText('Ready 001')
  fireEvent.click(headerBox())
  fireEvent.click(screen.getByRole('button', { name: `Select all ${count} ready to activate` }))
  await waitFor(() => expect(bar().getByRole('status').textContent).toContain(`${count} people selected`))
  fireEvent.click(bar().getByRole('button', { name: 'Activate' }))
  await dialog().findByRole('button', { name: `Activate ${count} people` })
}
