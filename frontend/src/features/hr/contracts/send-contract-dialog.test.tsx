import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi } from '@/test/render-app'
import { contractOf } from './contract-fixtures'
import { contractsKey } from './contracts-api'
import { SendContractDialog } from './send-contract-dialog'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

function setup(reply: { status: number; body?: unknown } = { status: 200, body: contractOf({ status: 'Sent' }) }) {
  const posts: { path: string; body: unknown }[] = []
  mockApi((_method, url, body) => {
    posts.push({ path: url.pathname, body })
    return reply
  })
  const queryClient = new QueryClient()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={queryClient}>
      <SendContractDialog contract={contractOf()} onClose={onClose} />
    </QueryClientProvider>,
  )
  const dialog = within(screen.getByRole('dialog', { name: 'Send contract' }))
  return { posts, invalidate, onClose, dialog }
}

describe('AC-04.6 send contract dialog', () => {
  it('says that the employee gets an email', () => {
    const { dialog } = setup()
    expect(dialog.getByText(/is emailed to the employee for signing\.$/)).toBeTruthy()
  })

  it('sends a null date without one, refreshes the list and closes', async () => {
    const { posts, invalidate, onClose, dialog } = setup()
    fireEvent.click(dialog.getByRole('button', { name: 'Send' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts).toEqual([{ path: '/api/admin/contracts/c-1/send', body: { expiresOn: null } }])
    expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toContainEqual(contractsKey('e-1'))
  })

  it('sends the sign-by date when one is entered', async () => {
    const { posts, onClose, dialog } = setup()
    fireEvent.change(dialog.getByLabelText('Sign by (optional)'), { target: { value: '2027-01-15' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts[0]?.body).toEqual({ expiresOn: '2027-01-15' })
  })
})

describe('AC-04.7 / AC-04.8 send errors', () => {
  it('shows the 400 on the date field and stays open', async () => {
    const { onClose, dialog } = setup({
      status: 400,
      body: { title: 'Bad', errors: { expiresOn: ['The sign-by date must be after today.'] } },
    })
    fireEvent.change(dialog.getByLabelText('Sign by (optional)'), { target: { value: '2020-01-01' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Send' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('The sign-by date must be after today.')
    expect(dialog.getByLabelText('Sign by (optional)').getAttribute('aria-invalid')).toBe('true')
    expect(onClose).not.toHaveBeenCalled()
  })

  it('shows the 409 message at form level and refreshes the list', async () => {
    const { invalidate, onClose, dialog } = setup({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['The sign-by date has passed; the contract is now Expired.'] } },
    })
    fireEvent.click(dialog.getByRole('button', { name: 'Send' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('The sign-by date has passed; the contract is now Expired.')
    expect(onClose).not.toHaveBeenCalled()
    expect(invalidate).toHaveBeenCalled()
  })

  it('shows the readable 502 detail and keeps the dialog open', async () => {
    const { onClose, dialog } = setup({
      status: 502,
      body: { title: 'Bad Gateway', detail: 'The email could not be sent. The contract is unchanged.' },
    })
    fireEvent.click(dialog.getByRole('button', { name: 'Send' }))

    expect((await dialog.findByRole('alert')).textContent).toBe('The email could not be sent. The contract is unchanged.')
    expect(onClose).not.toHaveBeenCalled()
    expect(dialog.getByRole<HTMLButtonElement>('button', { name: 'Send' }).disabled).toBe(false)
  })
})
