import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { hsDocumentDetailKey, hsDocumentsQueryKey } from '@/api/query-keys'
import { getAccessToken } from '@/auth/userManager'
import { noor, omar } from '@/test/employees'
import { mockApi } from '@/test/render-app'
import { AssignHsDocumentDialog, exceedsLimit } from './assign-hs-document-dialog'

vi.mock('@/auth/userManager')

afterEach(() => vi.restoreAllMocks())

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }
const inactive = { ...omar, id: '77777777-7777-4777-8777-777777777777', fullName: 'Inactive Person', lifecycleStatus: 'Inactive' as const }
const active = { ...omar, id: '88888888-8888-4888-8888-888888888888', fullName: 'Active Person', lifecycleStatus: 'Active' as const }

function setup(reply: Reply = { status: 200, body: { version: 2, assignedCount: 2, alreadyAssignedCount: 1 } }, employees = [noor, omar, inactive]) {
  const posts: { path: string; body: unknown }[] = []
  const gets: string[] = []
  mockApi((method, url, body) => {
    if (method === 'POST') {
      posts.push({ path: url.pathname, body })
      return reply
    }
    gets.push(url.pathname + url.search)
    return { status: 200, body: employees }
  })
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={queryClient}>
      <AssignHsDocumentDialog hsDocumentId="h-1" title="Fire safety" onClose={onClose} />
    </QueryClientProvider>,
  )
  return { posts, gets, invalidate, onClose }
}

const dialog = () => within(screen.getByRole('dialog', { name: 'Assign H&S document' }))
const assign = () => fireEvent.click(dialog().getByRole('button', { name: 'Assign' }))

describe('AC-05.6 assign to selected employees', () => {
  it('AC-52.12 offers the choices, not a page of the employee list', async () => {
    const { gets } = setup()
    expect(await dialog().findByRole('list', { name: 'Eligible employees' })).toBeTruthy()
    expect(gets).toEqual(['/api/admin/employees/choices'])
    expect(dialog().getByText(/Employees who already have it are skipped\.$/)).toBeTruthy()
  })

  it('lists only eligible employees, posts the ticked ids and shows the summary', async () => {
    const { posts, invalidate } = setup()
    fireEvent.click(await dialog().findByLabelText(/Noor Khan/))
    fireEvent.click(dialog().getByLabelText(/Omar Said/))
    expect(dialog().queryByLabelText(/Inactive Person/)).toBeNull()
    assign()

    expect(await dialog().findByText('Assigned 2')).toBeTruthy()
    expect(dialog().getByText('1 already assigned')).toBeTruthy()
    expect(posts).toEqual([{ path: '/api/admin/hs-documents/h-1/assignments', body: { employeeIds: [noor.id, omar.id], all: null } }])
    const keys = invalidate.mock.calls.map(([filters]) => filters?.queryKey)
    expect(keys).toContainEqual(hsDocumentDetailKey('h-1'))
    expect(keys).toContainEqual(hsDocumentsQueryKey)
    expect(keys).toContainEqual(['employees', 'hs-acknowledgements'])
  })

  it('lists an Active employee as eligible (AC-05.6, Slice 06)', async () => {
    setup(undefined, [active, inactive])

    expect(await dialog().findByLabelText(/Active Person/)).toBeTruthy()
    expect(dialog().queryByLabelText(/Inactive Person/)).toBeNull()
  })

  it('keeps Assign disabled until someone is ticked', async () => {
    setup()
    await dialog().findByLabelText(/Noor Khan/)
    expect((dialog().getByRole('button', { name: 'Assign' })).hasAttribute('disabled')).toBe(true)
  })

  it('shows an empty state when nobody is eligible', async () => {
    setup(undefined, [inactive])
    expect(await dialog().findByText('No eligible employees.')).toBeTruthy()
  })

  it('shows a load error with Retry when the employees cannot be loaded', async () => {
    mockApi(() => ({ status: 500, body: { title: 'x' } }))
    render(
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <AssignHsDocumentDialog hsDocumentId="h-1" title="Fire safety" onClose={vi.fn()} />
      </QueryClientProvider>,
    )
    expect(await dialog().findByText('Could not load the employees.')).toBeTruthy()
    expect(dialog().getByRole('button', { name: 'Retry' })).toBeTruthy()
  })
})

describe('AC-24.7 assign dialog choice, count and result', () => {
  it('AC-24.7 counts "N of M selected" over the eligible employees and shows each position', async () => {
    setup()
    await dialog().findByLabelText(/Noor Khan/)
    expect(dialog().getByText('0 of 2 selected')).toBeTruthy()
    fireEvent.click(dialog().getByLabelText(/Noor Khan/))
    expect(dialog().getByText('1 of 2 selected')).toBeTruthy()
    expect(dialog().getByText(noor.positionTitle)).toBeTruthy()
  })

  it('AC-24.7 hides the list for "All eligible employees"', async () => {
    setup()
    await dialog().findByLabelText(/Noor Khan/)
    fireEvent.click(dialog().getByLabelText('All eligible employees'))

    expect(dialog().queryByRole('list', { name: 'Eligible employees' })).toBeNull()
    expect(dialog().getByRole('button', { name: 'Assign' }).hasAttribute('disabled')).toBe(false)
  })

  it('AC-24.7 turns into its result with Close as the only button and leaves out "already assigned" when none were skipped', async () => {
    setup({ status: 200, body: { version: 2, assignedCount: 1, alreadyAssignedCount: 0 } })
    fireEvent.click(await dialog().findByLabelText(/Noor Khan/))
    assign()

    expect(await dialog().findByText('Assigned 1')).toBeTruthy()
    expect(dialog().queryByText(/already assigned/)).toBeNull()
    expect(dialog().getAllByRole('button').map((button) => button.textContent)).toEqual(['Close'])
  })
})

describe('AC-05.6 select all listed', () => {
  it('ticks every listed employee, then clears them', async () => {
    const { posts } = setup()
    const all = await dialog().findByLabelText('Select all listed')
    fireEvent.click(all)
    assign()
    expect(await dialog().findByText('Assigned 2')).toBeTruthy()
    expect(dialog().getByText('1 already assigned')).toBeTruthy()
    expect(posts[0]?.body).toEqual({ employeeIds: [noor.id, omar.id], all: null })
  })

  it('clears the ticks when everything is already ticked', async () => {
    setup()
    fireEvent.click(await dialog().findByLabelText('Select all listed'))
    fireEvent.click(dialog().getByLabelText('Select all listed'))
    expect(dialog().getByRole('button', { name: 'Assign' }).hasAttribute('disabled')).toBe(true)
  })
})

describe('AC-05.8 assign to all eligible employees', () => {
  it('posts all: true without ids', async () => {
    const { posts } = setup()
    fireEvent.click(await dialog().findByLabelText('All eligible employees'))
    assign()

    expect(await dialog().findByText('Assigned 2')).toBeTruthy()
    expect(dialog().getByText('1 already assigned')).toBeTruthy()
    expect(posts[0]?.body).toEqual({ all: true, employeeIds: null })
  })
})

describe('AC-05.6 limit of 500 explicit employees', () => {
  it('allows 500 and refuses 501', () => {
    expect(exceedsLimit(500)).toBe(false)
    expect(exceedsLimit(501)).toBe(true)
  })

  it('blocks submit above 500 selected and points to All', async () => {
    const many = Array.from({ length: 501 }, (_, i) => ({ ...noor, id: `00000000-0000-4000-8000-${String(i).padStart(12, '0')}`, fullName: `Person ${i}` }))
    const { posts } = setup(undefined, many)
    fireEvent.click(await dialog().findByLabelText('Select all listed'))

    expect(await dialog().findByText('Select at most 500, or use All')).toBeTruthy()
    const button = dialog().getByRole('button', { name: 'Assign' })
    expect(button.hasAttribute('disabled')).toBe(true)
    fireEvent.click(button)
    expect(posts).toHaveLength(0)

    fireEvent.click(dialog().getByLabelText('All eligible employees'))
    expect(button.hasAttribute('disabled')).toBe(false)
  })
})

describe('AC-05.10 assignment refused', () => {
  it('shows the 409 message, keeps the dialog open and refreshes the page behind it', async () => {
    const { invalidate, onClose } = setup({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['The H&S document is inactive. Reactivate it first.'] } },
    })
    fireEvent.click(await dialog().findByLabelText(/Noor Khan/))
    assign()

    expect(await dialog().findByText('The H&S document is inactive. Reactivate it first.')).toBeTruthy()
    expect(onClose).not.toHaveBeenCalled()
    await waitFor(() => expect(invalidate).toHaveBeenCalled())
  })

  it('shows a field error of a 400', async () => {
    setup({ status: 400, body: { title: 'Bad', errors: { employeeIds: ['One or more employees do not exist.'] } } })
    fireEvent.click(await dialog().findByLabelText(/Noor Khan/))
    assign()

    expect(await dialog().findByText('One or more employees do not exist.')).toBeTruthy()
  })
})

describe('AC-05.10 other refusals', () => {
  it.each([
    ['employee_not_eligible', 'An employee in this status cannot be assigned an H&S document. Nobody was assigned.'],
    ['hs_assignment_conflict', 'The assignment changed at the same time. Reload and try again.'],
  ])('shows the %s 409 message', async (_code, message) => {
    setup({ status: 409, body: { title: 'Conflict', errors: { status: [message] } } })
    fireEvent.click(await dialog().findByLabelText(/Noor Khan/))
    assign()

    expect(await dialog().findByText(message)).toBeTruthy()
  })
})
