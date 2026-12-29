import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { expect } from 'vitest'
import type { EmployeeDetail } from '@/features/hr/employees/employees-api'
import { detailId, employeeDetailOf } from './employees'
import { mockApi, renderApp } from './render-app'
import { sensitiveReply } from './sensitive'

export const payroll = (over: Partial<NonNullable<EmployeeDetail['payroll']>> = {}): NonNullable<EmployeeDetail['payroll']> => ({
  irdNumberMasked: null,
  taxCodeProvided: null,
  kiwiSaverProvided: null,
  bankAccountMasked: null,
  workRightsStatus: 'WorkVisa',
  visaExpiryMasked: '•• ••• 2027',
  visaExpired: false,
  visaExpiresSoon: false,
  ...over,
})

type Reply = { status: number; body?: unknown }

/** The employee page; `put` answers the save and may change `server.detail`, which every later read returns. */
export async function openRightToWork(detail: Partial<EmployeeDetail> = {}, put: (body: unknown) => Reply = () => ({ status: 200, body: {} })) {
  const server = { detail: employeeDetailOf(detail), sent: [] as unknown[], reads: 0 }
  mockApi((method, url, body) => {
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    if (url.pathname.endsWith('/right-to-work')) {
      server.sent.push(body)
      return put(body)
    }
    if (url.pathname === `/api/admin/employees/${detailId}`) {
      server.reads++
      return { status: 200, body: server.detail }
    }
    return { status: 200, body: [] }
  })
  renderApp(`/app/employees/${detailId}`)
  await screen.findByRole('heading', { name: 'Noor Khan' })
  const card = within(screen.getByRole('region', { name: 'Payroll & right to work' }))
  return { server, card }
}

export async function editRightToWork(card: Awaited<ReturnType<typeof openRightToWork>>['card']) {
  fireEvent.click(card.getByRole('button', { name: 'Edit right to work' }))
  return within(await screen.findByRole('dialog', { name: 'Edit right to work' }))
}

export const choose = (dialog: Awaited<ReturnType<typeof editRightToWork>>, status: string) =>
  fireEvent.change(dialog.getByLabelText('Right to work status'), { target: { value: status } })
export const enterDate = (dialog: Awaited<ReturnType<typeof editRightToWork>>, date: string) =>
  fireEvent.change(dialog.getByLabelText('Visa expiry date'), { target: { value: date } })
export const save = (dialog: Awaited<ReturnType<typeof editRightToWork>>) => fireEvent.click(dialog.getByRole('button', { name: 'Save' }))
export const gone = () => waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
