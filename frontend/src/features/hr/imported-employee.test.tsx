import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { taskNote } from '@/features/hr/dashboard/dashboard-format'
import type { DashboardTask } from '@/features/hr/dashboard/dashboard-api'
import { employeeDetailOf, noor, serveEmployees } from '@/test/employees'
import { renderApp } from '@/test/render-app'
import { signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('import: the way in', () => {
  it('AC-54.1 offers the import in the header and in the empty state', async () => {
    serveEmployees([])
    renderApp('/app/employees')

    expect(await screen.findByText(/or when you import the people who already work for you/)).toBeTruthy()
    const links = screen.getAllByRole('link', { name: 'Import employees' })
    expect(links.map((link) => link.getAttribute('href'))).toEqual(['/app/employees/import', '/app/employees/import'])
  })

  const needed = ['employees.manage', 'sites.manage', 'sensitive_data.read', 'pay.read'] as const

  it.each(needed)('AC-54.1 offers nothing to a member who lacks only %s', async (missing) => {
    signInAs('Admin', ['employees.read', ...needed.filter((permission) => permission !== missing)])
    serveEmployees([])
    renderApp('/app/employees')

    expect(await screen.findByText('Employees appear here when you activate a worker.')).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Import employees' })).toBeNull()
  })
})

describe('import: the imported employee', () => {
  it('AC-54.26 AC-54.25 says where the record came from, in the header and the history', async () => {
    const detail = employeeDetailOf({
      candidateId: null,
      history: [
        { action: 'EmployeeImported', reason: 'Already working here; no agreement or H&S acknowledgement on record', changedByEmail: 'hr@example.com', occurredAt: '2026-12-29T00:00:00Z' } as never,
      ],
    })
    serveEmployees([noor], () => detail)
    renderApp(`/app/employees/${noor.id}`)

    expect((await screen.findAllByText('Imported from a spreadsheet')).length).toBe(2)
    expect(screen.queryByRole('link', { name: 'Candidate record' })).toBeNull()
    expect(screen.getByText(/^Already working here; no agreement/)).toBeTruthy()
  })
})

describe('AC-54.33 the missing mandatory H&S document task', () => {
  const task: DashboardTask = { kind: 'HsMissing', count: 5, names: ['Aroha Ngata'], since: '2026-12-29T00:00:00Z', detail: null, subjectId: null, overdue: false }

  it('says since when the oldest person has waited', () => {
    expect(taskNote(task)).toBe('since 29 Dec 2026')
  })

  it('filters the employee list by the task', async () => {
    const api = serveEmployees([noor])
    renderApp('/app/employees?task=hs-missing')

    const rows = await screen.findByRole('row', { name: /Noor Khan/ })
    expect(within(rows).getByText('Chef')).toBeTruthy()
    expect(screen.getByText(/^Missing a mandatory H&S document/)).toBeTruthy()
    expect(api.calls.some((call) => call.query.includes('task=HsMissing'))).toBe(true)
  })
})
