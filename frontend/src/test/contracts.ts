import { screen, within } from '@testing-library/react'
import { detailId, employeeDetailOf } from './employees'
import { mockApi, renderApp } from './render-app'
import { sensitiveReply } from './sensitive'

export const contractsPath = `/api/admin/employees/${detailId}/contracts`

/** Serves the employee page and its contracts list (`list` is read on every GET, so tests can change it). */
export function serveContractsPage(list: () => { status: number; body?: unknown }, post?: (path: string) => { status: number; body?: unknown }) {
  const calls: { method: string; path: string; body: unknown }[] = []
  mockApi((method, url, body) => {
    calls.push({ method, path: url.pathname, body })
    // The page's view log (owners) and Show calls are not what these tests describe.
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    if (url.pathname === contractsPath && method === 'GET') return list()
    if (method === 'POST') return post?.(url.pathname) ?? { status: 200, body: {} }
    if (url.pathname.endsWith('/content')) return { status: 200, body: {} }
    // The H&S card and the page's outstanding alert read a list.
    if (url.pathname.endsWith('/hs-acknowledgements')) return { status: 200, body: [] }
    return { status: 200, body: employeeDetailOf() }
  })
  return calls
}

export async function openContracts() {
  renderApp(`/app/employees/${detailId}`)
  return within(await screen.findByRole('region', { name: 'Contracts' }))
}
