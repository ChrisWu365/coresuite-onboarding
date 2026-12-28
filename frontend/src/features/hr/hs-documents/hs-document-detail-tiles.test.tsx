import { screen, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, renderApp } from '@/test/render-app'
import { hsDetailOf, quizOf } from './hs-document-fixtures'

vi.mock('@/auth/userManager')

afterEach(() => vi.restoreAllMocks())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

function serve(detail: () => { status: number; body?: unknown }) {
  mockApi(() => detail())
}

describe('AC-24.5 H&S document detail layout', () => {
  it('AC-24.5 shows the four tiles, with a pending count above 0 in the warning colour', async () => {
    serve(() => ({ status: 200, body: hsDetailOf({ pendingCount: 4, acknowledgedCount: 9 }) }))
    renderApp('/app/hs-documents/h-1')

    const tile = async (label: string) => (await screen.findByText(label)).parentElement!
    expect((await tile('Current version')).textContent).toBe('Current versionv2')
    expect((await tile('Mandatory')).textContent).toBe('MandatoryYes')
    expect((await tile('Pending')).lastElementChild?.className).toContain('text-warning')
    expect((await tile('Pending')).textContent).toBe('Pending4')
    expect((await tile('Acknowledged')).textContent).toBe('Acknowledged9')
    expect((await tile('Acknowledged')).lastElementChild?.className).not.toContain('text-warning')
  })

  it('AC-24.5 shows the Description card only when the document has a description', async () => {
    serve(() => ({ status: 200, body: hsDetailOf({ description: null }) }))
    renderApp('/app/hs-documents/h-1')

    await screen.findByRole('heading', { name: 'Fire safety' })
    expect(screen.queryByRole('region', { name: 'Description' })).toBeNull()
    expect(screen.queryByText('Not provided')).toBeNull()
  })

  it('AC-24.5 shows the current version quiz card with the question count and the correct option ticked, and no card without a quiz', async () => {
    const base = hsDetailOf()
    serve(() => ({ status: 200, body: { ...base, versions: [{ ...base.versions[0]!, quiz: quizOf() }, base.versions[1]!] } }))
    renderApp('/app/hs-documents/h-1')

    const card = within(await screen.findByRole('region', { name: 'Quiz' }))
    expect(card.getByRole('heading', { name: 'Quiz · version 2' })).toBeTruthy()
    expect(card.getByText('3 questions')).toBeTruthy()
    expect(card.getByText('Right 1').parentElement?.textContent).toContain('(correct)')
    expect(card.getByText('Right 1').closest('li')?.className).toContain('text-success')
    expect(card.getByText('Wrong 1').closest('li')?.className).not.toContain('text-success')
  })

  it('AC-24.5 shows the quiz size of each version in the history, or "No quiz", and the Latest tag on the newest', async () => {
    const base = hsDetailOf()
    serve(() => ({ status: 200, body: { ...base, versions: [{ ...base.versions[0]!, quiz: quizOf() }, base.versions[1]!] } }))
    renderApp('/app/hs-documents/h-1')

    const history = within(await screen.findByRole('region', { name: 'Version history' }))
    expect(history.getByText('3 questions')).toBeTruthy()
    expect(history.getByText('No quiz')).toBeTruthy()
    expect(history.getAllByText('Latest')).toHaveLength(1)
    expect(within(history.getAllByRole('row')[1]!).getByText('Latest')).toBeTruthy()
  })

  it('AC-24.5 shows no quiz card when the current version has no quiz', async () => {
    serve(() => ({ status: 200, body: hsDetailOf() }))
    renderApp('/app/hs-documents/h-1')

    await screen.findByRole('heading', { name: 'Fire safety' })
    expect(screen.queryByRole('region', { name: 'Quiz' })).toBeNull()
  })
})
