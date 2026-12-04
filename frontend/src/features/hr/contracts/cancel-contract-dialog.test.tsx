import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi } from '@/test/render-app'
import { CancelContractDialog } from './cancel-contract-dialog'
import { contractOf } from './contract-fixtures'
import { contractsKey } from './contracts-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

function setup(reply: { status: number; body?: unknown }) {
  const paths: string[] = []
  mockApi((_method, url) => {
    paths.push(url.pathname)
    return reply
  })
  const queryClient = new QueryClient()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={queryClient}>
      <CancelContractDialog contract={contractOf({ status: 'Sent' })} onClose={onClose} />
    </QueryClientProvider>,
  )
  const dialog = within(screen.getByRole('dialog', { name: 'Cancel contract' }))
  return { paths, invalidate, onClose, dialog }
}

describe('AC-04.14 cancel contract dialog', () => {
  it('cancels, refreshes the employee contracts and closes', async () => {
    const { paths, invalidate, onClose, dialog } = setup({ status: 200, body: contractOf({ status: 'Cancelled' }) })
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel contract' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(paths).toEqual(['/api/admin/contracts/c-1/cancel'])
    expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toContainEqual(contractsKey('e-1'))
  })

  it('shows the server message on 409 and stays open, refreshing the list', async () => {
    const { invalidate, onClose, dialog } = setup({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['A signed contract cannot be cancelled.'] } },
    })
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel contract' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('A signed contract cannot be cancelled.')
    expect(onClose).not.toHaveBeenCalled()
    expect(invalidate).toHaveBeenCalled()
    expect(dialog.getByRole<HTMLButtonElement>('button', { name: 'Cancel contract' }).disabled).toBe(false)
  })

  it('says the contract no longer exists on 404', async () => {
    const { dialog } = setup({ status: 404, body: { title: 'Not found' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel contract' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('This contract no longer exists.')
  })

  it('falls back to a generic message on an unexpected failure', async () => {
    const { dialog } = setup({ status: 500, body: { title: 'x' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel contract' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
  })
})
