import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf, serveEmployeeDetail } from '@/test/employees'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})
afterEach(() => vi.restoreAllMocks())

type Write = Parameters<typeof serveEmployeeDetail>[1]

async function open(over: Parameters<typeof employeeDetailOf>[0] = {}, write?: Write) {
  const api = serveEmployeeDetail(employeeDetailOf(over), write)
  renderApp(`/employees/${detailId}`)
  await screen.findByRole('heading', { name: 'Noor Khan' })
  return api
}

const blocked = { status: 409, body: { title: 'Conflict', errors: { status: ['Not ready.'] }, missingItems: ['No signed contract', 'H&S not acknowledged'] } }
const activateButton = () => screen.getByRole('button', { name: 'Activate' })
const reasonField = () => screen.getByLabelText('Override reason')
const override = () => fireEvent.click(screen.getByRole('button', { name: 'Activate with override' }))
const activations = (api: Awaited<ReturnType<typeof open>>) => api.writes().filter((c) => c.path.endsWith('/activate'))

async function openBlockedDialog(write?: Write) {
  const api = await open({}, write ?? (() => blocked))
  fireEvent.click(activateButton())
  await screen.findByRole('dialog', { name: 'Employee is not ready to activate' })
  return api
}

describe('AC-06.1 plain activation', () => {
  it('posts without a reason and shows the Active badge', async () => {
    const api = await open({}, () => {
      api.set(employeeDetailOf({ lifecycleStatus: 'Active' }))
      return { status: 200 }
    })

    fireEvent.click(activateButton())

    await waitFor(() => expect(screen.getByText('Active')).toBeTruthy())
    expect(activations(api)[0]!.body).toEqual({ overrideReason: null })
    expect(screen.queryByRole('button', { name: 'Activate' })).toBeNull()
    expect(screen.queryByRole('dialog')).toBeNull()
  })
})

describe('AC-06.2 blocked activation', () => {
  it('lists the missing items in a dialog and leaves the status unchanged', async () => {
    await openBlockedDialog()

    const items = within(screen.getByRole('list', { name: 'Unmet items' })).getAllByRole('listitem')
    expect(items.map((i) => i.textContent)).toEqual(['No signed contract', 'H&S not acknowledged'])
    expect(screen.getByText('Onboarding in progress')).toBeTruthy()
  })
})

describe('AC-06.3 override reason', () => {
  it.each([
    ['blank', ''],
    ['whitespace only', '   \n '],
    ['over 500 characters', 'x'.repeat(501)],
  ])('rejects a %s reason without calling the server', async (_name, reason) => {
    const api = await openBlockedDialog()
    fireEvent.change(reasonField(), { target: { value: reason } })

    override()

    expect((await screen.findByText(/Enter a reason|at most 500/)).textContent).toBeTruthy()
    expect(activations(api)).toHaveLength(1)
  })

  it('sends a valid reason and shows Active', async () => {
    const api = await openBlockedDialog((call) => {
      if ((call.body as { overrideReason: string | null }).overrideReason === null) return blocked
      api.set(employeeDetailOf({ lifecycleStatus: 'Active' }))
      return { status: 200 }
    })
    fireEvent.change(reasonField(), { target: { value: 'Contract arrives Monday' } })

    override()

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(activations(api)[1]!.body).toEqual({ overrideReason: 'Contract arrives Monday' })
    await waitFor(() => expect(screen.getByText('Active')).toBeTruthy())
  })

  it('shows a server 400 on the reason field', async () => {
    await openBlockedDialog((call) =>
      (call.body as { overrideReason: string | null }).overrideReason === null
        ? blocked
        : { status: 400, body: { title: 'Bad', errors: { overrideReason: ['The override reason is invalid.'] } } },
    )
    fireEvent.change(reasonField(), { target: { value: 'ok' } })

    override()

    expect((await screen.findByText('The override reason is invalid.')).textContent).toBeTruthy()
    expect(screen.getByRole('dialog')).toBeTruthy()
  })

  it('shows a 409 from the override attempt in the dialog', async () => {
    await openBlockedDialog((call) =>
      (call.body as { overrideReason: string | null }).overrideReason === null
        ? blocked
        : { status: 409, body: { title: 'Conflict', errors: { status: ['The employee cannot be activated from its current status.'] } } },
    )
    fireEvent.change(reasonField(), { target: { value: 'ok' } })

    override()

    expect((await screen.findByText('The employee cannot be activated from its current status.')).textContent).toBeTruthy()
  })

  it('closes the dialog on Cancel', async () => {
    await openBlockedDialog()

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  })
})

describe('AC-06.4 refused transition', () => {
  it('shows a refused activation inline', async () => {
    await open({}, () => ({
      status: 409,
      body: { title: 'Conflict', errors: { status: ['The employee cannot be activated from its current status.'] } },
    }))

    fireEvent.click(activateButton())

    expect((await screen.findByRole('alert')).textContent).toBe('The employee cannot be activated from its current status.')
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('shows another failure inline with a generic message', async () => {
    await open({}, () => ({ status: 500, body: { title: 'Boom' } }))

    fireEvent.click(activateButton())

    expect((await screen.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
  })

  it.each(['Active', 'OffboardingInProgress', 'Inactive'] as const)('hides Activate for a %s employee', async (lifecycleStatus) => {
    await open({ lifecycleStatus })

    expect(screen.queryByRole('button', { name: 'Activate' })).toBeNull()
  })
})
