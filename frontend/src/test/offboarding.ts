import { screen } from '@testing-library/react'
import { vi } from 'vitest'
import { detailId, employeeDetailOf, serveEmployeeDetail } from './employees'
import { renderApp } from './render-app'

export type Write = Parameters<typeof serveEmployeeDetail>[1]

export async function open(over: Parameters<typeof employeeDetailOf>[0] = {}, write?: Write) {
  const api = serveEmployeeDetail(employeeDetailOf(over), write)
  renderApp(`/app/employees/${detailId}`)
  await screen.findByRole('heading', { name: 'Noor Khan' })
  return api
}

export const conflict = (message: string) => ({ status: 409, body: { title: 'Conflict', errors: { status: [message] } } })
export const offboardingCalls = (api: Awaited<ReturnType<typeof open>>, suffix = '/offboarding') =>
  api.writes().filter((c) => c.path.endsWith(suffix))

/** Holds every POST until the returned function is called (a deferred response). */
export function holdPosts() {
  let release: () => void = () => {}
  const gate = new Promise<void>((resolve) => (release = resolve))
  const real = vi.mocked(fetch).getMockImplementation()!
  vi.mocked(fetch).mockImplementation(async (input, init) => {
    if ((input as Request).method === 'POST') await gate
    return real(input, init)
  })
  return release
}
