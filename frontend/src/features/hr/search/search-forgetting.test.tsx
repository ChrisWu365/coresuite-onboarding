import { QueryClient } from '@tanstack/react-query'
import { fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { openBox, serveSearch, typeIn } from '@/test/search'

vi.mock('@/auth/userManager')

beforeEach(() => vi.mocked(getAccessToken).mockResolvedValue('token-123'))

async function setup() {
  const api = serveSearch()
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  renderApp('/app/sites', client)
  const opened = await openBox()
  const held = () => client.getQueryCache().findAll({ queryKey: ['search'] })
  return { ...api, ...opened, held }
}

const close = () => fireEvent.click(screen.getByRole('button', { name: 'Close' }))

describe('what the box leaves behind', () => {
  it('AC-59.9 keeps no answer after closing', async () => {
    const { field, box, held } = await setup()
    typeIn(field, 'mia')
    await box.findByRole('option', { name: /Mia Chen/ })
    expect(held().length).toBeGreaterThan(0)

    close()

    await waitFor(() => expect(held()).toHaveLength(0))
  })

  it('AC-59.9 aborts the request in flight and keeps no query after closing', async () => {
    const { server, field, requests, held } = await setup()
    server.answer = () => undefined
    typeIn(field, 'mia')
    await waitFor(() => expect(requests).toHaveLength(1))

    close()

    await waitFor(() => expect(held()).toHaveLength(0))
    expect(requests[0]!.signal.aborted).toBe(true)
  })

  it('AC-59.14 keeps no answer after an access change', async () => {
    const { server, field, box, held } = await setup()
    typeIn(field, 'mi')
    await box.findByRole('option', { name: /Mia Chen/ })
    server.version = 'v2'

    typeIn(field, 'mia')
    await box.findByText('Search again to see what you can open now.')

    await waitFor(() => expect(held()).toHaveLength(0))
  })
})
