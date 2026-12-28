import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { noor } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'
import { depot } from '@/test/sites'
import type { SiteAssignment } from '@/features/hr/assignments/assignments-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const active: SiteAssignment = {
  id: 'a-1',
  employeeId: noor.id,
  employeeName: 'Noor Khan',
  positionTitle: 'Chef',
  roleAtSite: 'Sous chef',
  startDate: '2026-12-07',
  endDate: null,
  isActive: true,
}

describe('site detail states', () => {
  it('shows a loading message first', async () => {
    mockApi(() => ({ status: 200, body: depot }))
    renderApp(`/app/sites/${depot.id}`)
    expect(await screen.findByText('Loading…')).toBeTruthy()
  })

  it('says "Site not found" for an unknown site without retrying', async () => {
    let requests = 0
    mockApi((_method, url) => {
      if (url.pathname.startsWith('/api/admin/sites/')) requests += 1
      return { status: 404, body: { status: 404, title: 'Not Found' } }
    })
    renderApp(`/app/sites/${depot.id}`)

    expect((await screen.findByRole('alert')).textContent).toBe('Site not found')
    expect(requests).toBe(1)
  })

  it('reports a failed load', async () => {
    mockApi(() => ({ status: 500, body: { title: 'Server error' } }))
    renderApp(`/app/sites/${depot.id}`)

    const alert = await screen.findByRole('alert')
    expect(alert.textContent).toBe('Could not load the site. Reload the page to try again.')
  })

  it('reports failed assignments while the summary still shows', async () => {
    mockApi((_method, url) =>
      url.pathname.endsWith('/assignments')
        ? { status: 500, body: { title: 'Server error' } }
        : { status: 200, body: depot },
    )
    renderApp(`/app/sites/${depot.id}`)

    await screen.findByRole('heading', { name: 'Auckland Depot' })
    const alert = await screen.findByText('Could not load the assignments. Reload the page to try again.')
    expect(alert).toBeTruthy()
  })
})

describe('site detail retry', () => {
  it('retries a failed assignments load and then lists the assignments', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname.endsWith('/assignments')) {
        return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: [active] }
      }
      return { status: 200, body: depot }
    })
    renderApp(`/app/sites/${depot.id}`)

    await screen.findByText('Could not load the assignments. Reload the page to try again.')
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('row', { name: /Noor Khan/ })).toBeTruthy()
  })

  it('retries a failed site load and then shows the site', async () => {
    let failing = true
    mockApi((_method, url) => {
      if (url.pathname.endsWith('/assignments')) return { status: 200, body: [] }
      return failing ? { status: 500, body: { title: 'Server error' } } : { status: 200, body: depot }
    })
    renderApp(`/app/sites/${depot.id}`)

    await screen.findByText('Could not load the site. Reload the page to try again.')
    failing = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('heading', { name: 'Auckland Depot' })).toBeTruthy()
  })
})
