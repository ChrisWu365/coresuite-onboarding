import { screen } from '@testing-library/react'
import type { EmployeeDetail } from '@/features/hr/employees/employees-api'
import { detailId, employeeDetailOf } from './employees'
import { mockApi, renderApp } from './render-app'
import { sensitiveReply } from './sensitive'

export type EmployeeLists = { hs?: unknown[]; contracts?: unknown[] }

/** Opens the employee page; serves the detail plus the two lists the contracts / H&S cards and the outstanding alert read, and counts the GETs of each list. */
export async function openEmployee(detail: Partial<EmployeeDetail> = {}, { hs = [], contracts = [] }: EmployeeLists = {}) {
  const gets = { hs: 0, contracts: 0 }
  mockApi((method, url, body) => {
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    if (url.pathname.endsWith('/hs-acknowledgements')) {
      if (method === 'GET') gets.hs++
      return { status: 200, body: hs }
    }
    if (url.pathname.endsWith('/contracts')) {
      if (method === 'GET') gets.contracts++
      return { status: 200, body: contracts }
    }
    return { status: 200, body: employeeDetailOf(detail) }
  })
  renderApp(`/app/employees/${detailId}`)
  await screen.findByRole('heading', { name: 'Noor Khan', level: 1 })
  return gets
}
