import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { bar, headerBox, readyPeople, region, rowBox, serveActivation } from '@/test/activation'
import { grace } from '@/test/candidates'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const boxes = () => screen.queryAllByRole('checkbox')

async function open(path = '/app/candidates') {
  const router = renderApp(path)
  await screen.findByText('Ready 001')
  return router
}

describe('selecting candidates', () => {
  it.each(['/app/candidates', '/app/candidates?tab=needs-you', '/app/candidates?status=ReadyForActivation'])(
    'AC-62.1 gives only the ready people a checkbox on %s',
    async (path) => {
      serveActivation([...readyPeople(2), { ...grace, stage: 'NeedsYou' }])
      await open(path)
      expect(headerBox()).toBeTruthy()
      expect(rowBox('Ready 001')).toBeTruthy()
      expect(screen.queryByRole('checkbox', { name: 'Select Grace Hopper' })).toBeNull()
    },
  )

  it.each([
    ['/app/candidates?tab=finished', { ...readyPeople(1)[0]!, stage: 'Finished' as const }],
    ['/app/candidates?tab=waiting', { ...readyPeople(1)[0]!, stage: 'WaitingOnCandidate' as const }],
    ['/app/candidates?task=link-expired', { ...readyPeople(1)[0]!, linkExpired: true }],
  ])('AC-62.1 has no checkboxes on %s', async (path, person) => {
    serveActivation([person])
    await open(path)
    expect(boxes()).toHaveLength(0)
  })

  it('AC-62.1 has no checkboxes on a page with nobody ready', async () => {
    serveActivation([grace])
    renderApp('/app/candidates')
    await screen.findByText('Grace Hopper')
    expect(boxes()).toHaveLength(0)
  })

  it.each([['candidates.read', 'candidates.manage'], ['candidates.read', 'sensitive_data.read']] as const)(
    'AC-62.1 has no checkboxes with only %s and %s',
    async (...permissions) => {
      signInAs('Member', [...permissions])
      serveActivation()
      await open()
      expect(boxes()).toHaveLength(0)
      expect(region()).toBeNull()
    },
  )

  it('AC-62.2 AC-62.3 keeps the bar on every tab and counts who is not on the page', async () => {
    serveActivation()
    const router = await open()
    fireEvent.click(rowBox('Ready 001'))
    fireEvent.click(rowBox('Ready 002'))
    expect(bar().getByRole('status').textContent).toBe('2 people selected')

    fireEvent.click(screen.getByRole('button', { name: /^Finished/ }))
    await screen.findByText('Nobody here.')
    expect(bar().getByRole('status').textContent).toBe('2 people selected, 2 of them not on this page')
    expect(bar().getByRole('button', { name: 'Activate' })).toBeTruthy()
    expect(router.state.location.search).toEqual({ tab: 'finished' })

    fireEvent.click(bar().getByRole('button', { name: 'Clear' }))
    expect(region()).toBeNull()
  })

  it('AC-62.3 keeps the selection apart from the employees and after coming back', async () => {
    serveActivation()
    const router = await open()
    fireEvent.click(rowBox('Ready 001'))
    await act(() => router.navigate({ to: '/app/employees' }))
    await screen.findByRole('heading', { name: 'Employees' })
    expect(region()).toBeNull()
    await act(() => router.navigate({ to: '/app/candidates' }))
    await screen.findByText('Ready 001')
    expect(rowBox('Ready 001').checked).toBe(true)
  })

  it('AC-62.3 cannot tick rows that are not yet those of the typed search', async () => {
    serveActivation()
    await open()
    fireEvent.change(screen.getByRole('searchbox', { name: 'Search candidates' }), { target: { value: 'Ready 00' } })
    expect(rowBox('Ready 001').disabled).toBe(true)
    expect(headerBox().disabled).toBe(true)
    await waitFor(() => expect(rowBox('Ready 001').disabled).toBe(false))
  })

  it('AC-62.4 offers everyone ready in the list and adds them', async () => {
    const server = serveActivation(readyPeople(60))
    await open()
    fireEvent.click(headerBox())
    fireEvent.click(bar().getByRole('button', { name: 'Select all 60 ready to activate' }))
    await waitFor(() => expect(bar().getByRole('status').textContent).toContain('60 people selected'))
    expect(server.gets).toContain('/api/admin/candidates/ready-ids?tab=InProgress')
  })

  it('AC-62.4 says up to 500 and shows a failure that can be tried again', async () => {
    const server = serveActivation(readyPeople(501))
    server.idsReply = { status: 500 }
    await open()
    fireEvent.click(headerBox())
    fireEvent.click(bar().getByRole('button', { name: 'Select up to 500 of 501' }))
    expect((await bar().findByRole('alert')).textContent).toContain('Could not select everyone.')

    server.idsReply = undefined
    fireEvent.click(bar().getByRole('button', { name: 'Retry' }))
    await waitFor(() => expect(bar().getByRole('status').textContent).toContain('500 people selected'))
    expect(bar().getByText('500 people are the most you can select at once.')).toBeTruthy()
  })

  it('AC-62.5 a click on the cell of the checkbox does not open the candidate', async () => {
    serveActivation()
    const router = await open()
    fireEvent.click(rowBox('Ready 001').closest('td')!.querySelector('label')!)
    expect(rowBox('Ready 001').checked).toBe(true)
    expect(router.state.location.pathname).toBe('/app/candidates')
  })
})
