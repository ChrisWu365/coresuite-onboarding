import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { employeesQueryKey, siteAssignmentsKey } from '@/api/query-keys'
import { mockApi } from '@/test/render-app'
import { EndAssignmentDialog } from './end-assignment-dialog'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const assignment = { id: 'a-1', employeeId: 'e-1', startDate: '2026-12-07' }
type Reply = { status: number; body?: unknown }

function setup(post: (body: unknown) => Reply = () => ({ status: 200, body: {} })) {
  const posts: { path: string; body: unknown }[] = []
  mockApi((_method, url, body) => {
    posts.push({ path: url.pathname, body })
    return post(body)
  })
  const queryClient = new QueryClient()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={queryClient}>
      <EndAssignmentDialog assignment={assignment} siteId="s-1" onClose={onClose} />
    </QueryClientProvider>,
  )
  return { posts, invalidate, onClose }
}

const dialog = () => within(screen.getByRole('dialog', { name: 'End assignment' }))
const enter = (value: string) => fireEvent.change(dialog().getByLabelText('End date'), { target: { value } })
const submit = () => fireEvent.click(dialog().getByRole('button', { name: 'End assignment' }))

describe('end assignment dialog', () => {
  it('ends the assignment, refreshes the employee and site queries and closes', async () => {
    const { posts, invalidate, onClose } = setup()
    enter('2026-12-20')
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts).toEqual([{ path: '/api/admin/employees/e-1/sites/a-1/end', body: { endDate: '2026-12-20' } }])
    const keys = invalidate.mock.calls.map(([filters]) => filters?.queryKey)
    expect(keys).toContainEqual(employeesQueryKey)
    expect(keys).toContainEqual(siteAssignmentsKey('s-1'))
  })

  it('AC-27.2 accepts a date far in the future and submits it unchanged', async () => {
    const { posts, onClose } = setup()
    enter('2099-01-31')
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts).toEqual([{ path: '/api/admin/employees/e-1/sites/a-1/end', body: { endDate: '2099-01-31' } }])
    expect(screen.queryByText(/future/i, { selector: '[role="alert"]' })).toBeNull()
  })

  it('accepts the start date itself as the last day', async () => {
    const { posts, onClose } = setup()
    enter('2026-12-07')
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts).toHaveLength(1)
  })

  it('requires a date', async () => {
    const { posts } = setup()
    submit()

    expect(await dialog().findByText('End date is required.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('refuses an end date before the start date without calling the server', async () => {
    const { posts, onClose } = setup()
    enter('2026-12-06')
    submit()

    expect(await dialog().findByText('End date cannot be before the start date (7 Dec 2026).')).toBeTruthy()
    expect(posts).toHaveLength(0)
    expect(onClose).not.toHaveBeenCalled()
  })

  it('shows the server end-date message on the field', async () => {
    setup(() => ({ status: 400, body: { title: 'Bad', errors: { endDate: ['The end date is before the start date.'] } } }))
    enter('2026-12-20')
    submit()

    expect((await dialog().findByRole('alert')).textContent).toBe('The end date is before the start date.')
  })

  it('shows a 409 (already ended) as the form-level message', async () => {
    const { onClose } = setup(() => ({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['This assignment has already ended.'] } },
    }))
    enter('2026-12-20')
    submit()

    expect((await dialog().findByRole('alert')).textContent).toBe('This assignment has already ended.')
    expect(onClose).not.toHaveBeenCalled()
  })

  it('AC-27.2 shows the assignment_ended 409 (the end date has already passed) as the form-level message', async () => {
    const { onClose } = setup(() => ({
      status: 409,
      body: { title: 'Conflict', code: 'assignment_ended', errors: { status: ['This assignment has already ended.'] } },
    }))
    enter('2099-01-31')
    submit()

    expect((await dialog().findByRole('alert')).textContent).toBe('This assignment has already ended.')
    expect(onClose).not.toHaveBeenCalled()
  })

  it('refuses a date that does not exist', async () => {
    const { posts } = setup()
    // jsdom blanks an impossible value in a date input (as browsers do), so the field is made a text input to reach the schema.
    dialog().getByLabelText<HTMLInputElement>('End date').type = 'text'
    enter('2026-02-30')
    submit()

    expect(await dialog().findByText('Enter a valid date.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('cannot be closed while the request is in flight', async () => {
    let release: () => void = () => {}
    const gate = new Promise<void>((resolve) => (release = resolve))
    const { onClose } = setup()
    const real = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if ((input as Request).method === 'POST') await gate
      return real(input, init)
    })
    enter('2026-12-20')
    submit()

    await waitFor(() => expect(dialog().getByRole('button', { name: 'Ending…' })).toBeTruthy())
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    expect(dialog().getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(true)
    expect(onClose).not.toHaveBeenCalled()

    release()
    await waitFor(() => expect(onClose).toHaveBeenCalled())
  })

  it('closes on Cancel', () => {
    const { onClose } = setup()
    fireEvent.click(dialog().getByRole('button', { name: 'Cancel' }))
    expect(onClose).toHaveBeenCalled()
  })
})
