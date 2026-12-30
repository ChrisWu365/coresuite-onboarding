import { QueryClient, QueryClientProvider, useQuery } from '@tanstack/react-query'
import { act, renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { meQueryOptions, type MeResponse } from '@/api/me-api'
import { adminUser, mockSignedInApi } from '@/test/render-app'
import { getAccessToken } from '@/auth/userManager'
import { usePermissionRefresh } from './use-permission-refresh'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
  mockSignedInApi()
})

const tenantId = adminUser.tenants[0]!.id
const meWith = (accessVersion: string): MeResponse => ({
  ...adminUser,
  isPlatformAdmin: false,
  tenants: adminUser.tenants.map((tenant) => ({ ...tenant, accessVersion })),
})

async function start(first: MeResponse) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  client.setQueryData(meQueryOptions.queryKey, first)
  client.setQueryData(['employees', 'left-page'], ['a person'])
  const read = vi.fn(() => Promise.resolve(['a person']))
  const other = vi.fn(() => Promise.resolve(['a site']))
  const hook = renderHook(
    () => {
      usePermissionRefresh(tenantId)
      useQuery({ queryKey: ['sites', 'open-page'], queryFn: other })
      return useQuery({ queryKey: ['employees', 'open-page'], queryFn: read })
    },
    { wrapper: ({ children }: { children: ReactNode }) => <QueryClientProvider client={client}>{children}</QueryClientProvider> },
  )
  await waitFor(() => expect(hook.result.current.data).toBeDefined())
  return { client, read, other, result: hook.result }
}

describe('AC-55.25 stored answers when the access changes', () => {
  it('AC-55.25 AC-55.18 another access version drops what is stored and reads the open page again', async () => {
    const { client, read } = await start(meWith('v1'))

    act(() => void client.setQueryData(meQueryOptions.queryKey, meWith('v2')))

    await waitFor(() => expect(read).toHaveBeenCalledTimes(2))
    expect(client.getQueryData(['employees', 'left-page'])).toBeUndefined()
    expect(client.getQueryData(meQueryOptions.queryKey)).toEqual(meWith('v2'))
  })

  it('AC-55.25 keeps everything while the access version stays the same', async () => {
    const { client, read } = await start(meWith('v1'))

    act(() => void client.setQueryData(meQueryOptions.queryKey, { ...meWith('v1'), email: 'other@example.com' }))

    expect(read).toHaveBeenCalledTimes(1)
    expect(client.getQueryData(['employees', 'left-page'])).toEqual(['a person'])
  })

  it('AC-55.18 an open page whose answer is now refused loses the old one', async () => {
    const { client, read, result } = await start(meWith('v1'))
    read.mockImplementation(() => Promise.reject(new Error('not found')))

    act(() => void client.setQueryData(meQueryOptions.queryKey, meWith('v2')))

    await waitFor(() => expect(result.current.isError).toBe(true))
    await waitFor(() => expect(result.current.data).toBeUndefined())
  })

  it('AC-55.18 drops a refused answer without waiting for a slower one', async () => {
    const { client, read, other, result } = await start(meWith('v1'))
    read.mockImplementation(() => Promise.reject(new Error('not found')))
    other.mockImplementation(() => new Promise<never>(() => {}))

    act(() => void client.setQueryData(meQueryOptions.queryKey, meWith('v2')))

    await waitFor(() => expect(result.current.isError).toBe(true))
    await waitFor(() => expect(result.current.data).toBeUndefined())
  })
})
