import { screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { renderApp } from '@/test/render-app'
import { openBox, serveSearch, typeIn } from '@/test/search'

vi.mock('@/auth/userManager')

beforeEach(() => vi.mocked(getAccessToken).mockResolvedValue('token-123'))

async function setup() {
  const api = serveSearch()
  renderApp('/app/sites')
  const opened = await openBox()
  typeIn(opened.field, 'mi')
  await opened.box.findByRole('option', { name: /Mia Chen/ })
  return { ...api, ...opened }
}

describe('a change of access while the box is open', () => {
  it('AC-59.14 empties the text and the answers and says so', async () => {
    const { server, field, box } = await setup()
    server.version = 'v2'

    typeIn(field, 'mia')

    expect(await box.findByText('Search again to see what you can open now.')).toBeTruthy()
    const fresh = box.getByRole<HTMLInputElement>('combobox')
    expect(fresh.value).toBe('')
    expect(box.queryByRole('option')).toBeNull()
    expect(box.getByRole('status').textContent).toBe('Your access has changed')
    await waitFor(() => expect(document.activeElement).toBe(fresh))
  })

  it('AC-59.14 closes the box when every searched area is lost', async () => {
    const { server, field } = await setup()
    server.version = 'v2'
    server.permissions = ['members.read']

    typeIn(field, 'mia')

    await waitFor(() => expect(screen.queryByRole('dialog', { name: 'Search' })).toBeNull())
    expect(screen.queryAllByRole('button', { name: 'Search' })).toHaveLength(0)
  })
})
