import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { employeesQueryKey, siteAssignmentsKey } from '@/api/query-keys'
import { noor } from '@/test/employees'
import { mockApi } from '@/test/render-app'
import { depot } from '@/test/sites'
import { AssignSiteDialog } from './assign-site-dialog'
import type { Choices } from './choice-select'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

type Reply = { status: number; body?: unknown }

const siteChoices: Choices = {
  options: [{ value: depot.id, label: depot.name }],
  isPending: false,
  isError: false,
  onRetry: () => {},
}
const employeeChoices: Choices = { ...siteChoices, options: [{ value: noor.id, label: noor.fullName }] }

function setup(
  props: { employeeId?: string; siteId?: string; choices?: Choices },
  post: (body: unknown) => Reply = () => ({ status: 201, body: {} }),
) {
  const posts: { path: string; body: unknown }[] = []
  mockApi((method, url, body) => {
    if (method === 'POST') {
      posts.push({ path: url.pathname, body })
      return post(body)
    }
    return { status: 200, body: {} }
  })
  const queryClient = new QueryClient()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={queryClient}>
      <AssignSiteDialog choices={props.employeeId ? siteChoices : employeeChoices} {...props} onClose={onClose} />
    </QueryClientProvider>,
  )
  return { posts, invalidate, onClose }
}

const dialog = () => within(screen.getByRole('dialog', { name: 'Assign to a site' }))
const submit = () => fireEvent.click(dialog().getByRole('button', { name: 'Assign' }))
async function fillEmployeeSideForm(role = 'Chef de partie') {
  await dialog().findByRole('option', { name: 'Auckland Depot' })
  fireEvent.change(dialog().getByLabelText('Site'), { target: { value: depot.id } })
  fireEvent.change(dialog().getByLabelText('Role at site (optional)'), { target: { value: role } })
  fireEvent.change(dialog().getByLabelText('Start date'), { target: { value: '2026-12-07' } })
}

describe('assign site dialog (employee fixed)', () => {
  it('lists the sites passed as choices and posts the assignment, then refreshes and closes', async () => {
    const { posts, invalidate, onClose } = setup({ employeeId: noor.id })
    await within(await screen.findByRole('dialog')).findByRole('option', { name: 'Auckland Depot' })
    expect(dialog().queryByLabelText('Employee')).toBeNull()

    await fillEmployeeSideForm()
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts).toEqual([
      {
        path: `/api/admin/employees/${noor.id}/sites`,
        body: { siteId: depot.id, roleAtSite: 'Chef de partie', startDate: '2026-12-07' },
      },
    ])
    const keys = invalidate.mock.calls.map(([filters]) => filters?.queryKey)
    expect(keys).toContainEqual(employeesQueryKey)
    expect(keys).toContainEqual(siteAssignmentsKey(depot.id))
  })

  it('sends an empty role as null', async () => {
    const { posts, onClose } = setup({ employeeId: noor.id })
    await fillEmployeeSideForm('   ')
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts[0]?.body).toMatchObject({ roleAtSite: null })
  })

  it('validates before sending: site and start date required, role at most 100 characters', async () => {
    const { posts } = setup({ employeeId: noor.id })
    await within(await screen.findByRole('dialog')).findByRole('option', { name: 'Auckland Depot' })

    submit()
    expect(await dialog().findByText('Choose a site.')).toBeTruthy()
    expect(dialog().getByText('Start date is required.')).toBeTruthy()

    fireEvent.change(dialog().getByLabelText('Site'), { target: { value: depot.id } })
    fireEvent.change(dialog().getByLabelText('Start date'), { target: { value: '2026-12-07' } })
    fireEvent.change(dialog().getByLabelText('Role at site (optional)'), { target: { value: 'x'.repeat(101) } })
    // maxLength stops typing but not a pasted value in this test, so the schema message must appear.
    submit()
    expect(await dialog().findByText('Role at site must be 100 characters or fewer.')).toBeTruthy()
    expect(posts).toHaveLength(0)
  })

  it('shows a 409 as the form-level message and keeps the dialog open', async () => {
    const { onClose, invalidate } = setup({ employeeId: noor.id }, () => ({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['The employee is already assigned to this site.'] } },
    }))
    await fillEmployeeSideForm()
    submit()

    expect((await dialog().findByRole('alert')).textContent).toBe('The employee is already assigned to this site.')
    expect(onClose).not.toHaveBeenCalled()
    // The pages refresh so they show what the server has.
    await waitFor(() => expect(invalidate).toHaveBeenCalled())
  })

  it('puts server validation messages on their fields', async () => {
    setup({ employeeId: noor.id }, () => ({
      status: 400,
      body: {
        title: 'Bad',
        errors: { siteId: ['Site is wrong.'], roleAtSite: ['Role is wrong.'], startDate: ['Date is wrong.'] },
      },
    }))
    await fillEmployeeSideForm()
    submit()

    expect(await dialog().findByText('Site is wrong.')).toBeTruthy()
    expect(dialog().getByText('Role is wrong.')).toBeTruthy()
    expect(dialog().getByText('Date is wrong.')).toBeTruthy()
  })

  it('shows a generic message for a failure without field details', async () => {
    setup({ employeeId: noor.id }, () => ({ status: 500, body: { title: 'Boom' } }))
    await fillEmployeeSideForm()
    submit()

    expect((await dialog().findByRole('alert')).textContent).toBe('The action failed. Please try again.')
  })

  it('cannot be closed while the request is in flight', async () => {
    let release: () => void = () => {}
    const gate = new Promise<void>((resolve) => (release = resolve))
    const { onClose } = setup({ employeeId: noor.id })
    const real = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation(async (input, init) => {
      if ((input as Request).method === 'POST') await gate
      return real(input, init)
    })
    await fillEmployeeSideForm()
    submit()

    await waitFor(() => expect(dialog().getByRole('button', { name: 'Assigning…' })).toBeTruthy())
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    expect((dialog().getByRole('button', { name: 'Cancel' }) as HTMLButtonElement).disabled).toBe(true)
    expect(onClose).not.toHaveBeenCalled()

    release()
    await waitFor(() => expect(onClose).toHaveBeenCalled())
  })

  it('closes on Cancel', async () => {
    const { onClose } = setup({ employeeId: noor.id })
    fireEvent.click(dialog().getByRole('button', { name: 'Cancel' }))
    expect(onClose).toHaveBeenCalled()
  })
})

describe('assign site dialog (site fixed)', () => {
  it('offers the employees, hides the site select and posts for the chosen employee', async () => {
    const { posts, onClose } = setup({ siteId: depot.id })
    expect(dialog().getByRole('option', { name: 'Noor Khan' })).toBeTruthy()
    expect(dialog().queryByLabelText('Site')).toBeNull()

    submit()
    expect(await dialog().findByText('Choose an employee.')).toBeTruthy()

    fireEvent.change(dialog().getByLabelText('Employee'), { target: { value: noor.id } })
    fireEvent.change(dialog().getByLabelText('Start date'), { target: { value: '2026-12-07' } })
    submit()

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(posts[0]).toEqual({
      path: `/api/admin/employees/${noor.id}/sites`,
      body: { siteId: depot.id, roleAtSite: null, startDate: '2026-12-07' },
    })
  })
})

describe('assign site dialog choice states', () => {
  const retry = vi.fn()
  const state = (over: Partial<Choices>): Choices => ({ ...siteChoices, onRetry: retry, ...over })
  const submitButton = () => dialog().getByRole('button', { name: 'Assign' }) as HTMLButtonElement

  it.each([
    ['Site', { employeeId: noor.id }],
    ['Employee', { siteId: depot.id }],
  ])('shows loading for the %s select: select and submit disabled', (label, props) => {
    setup({ ...props, choices: state({ options: [], isPending: true }) })
    expect((dialog().getByLabelText(label) as HTMLSelectElement).disabled).toBe(true)
    expect(dialog().getByRole('option', { name: 'Loading…' })).toBeTruthy()
    expect(submitButton().disabled).toBe(true)
  })

  it.each([
    ['sites', { employeeId: noor.id }],
    ['employees', { siteId: depot.id }],
  ])('shows a retryable error when the %s fail to load', (noun, props) => {
    retry.mockClear()
    setup({ ...props, choices: state({ options: [], isError: true }) })
    expect(dialog().getByRole('alert').textContent).toContain(`Could not load the ${noun}.`)
    expect(submitButton().disabled).toBe(true)
    fireEvent.click(dialog().getByRole('button', { name: 'Retry' }))
    expect(retry).toHaveBeenCalledTimes(1)
  })

  it.each([
    ['No active sites. Create or reactivate a site first.', { employeeId: noor.id }],
    ['No employees yet.', { siteId: depot.id }],
  ])('shows "%s" and disables submit when there is nothing to choose', (message, props) => {
    setup({ ...props, choices: state({ options: [] }) })
    expect(dialog().getByText(message)).toBeTruthy()
    expect(submitButton().disabled).toBe(true)
  })
})
