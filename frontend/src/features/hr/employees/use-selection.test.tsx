import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, renderHook } from '@testing-library/react'
import type { ReactNode } from 'react'
import { describe, expect, it } from 'vitest'
import { meQueryOptions, type MeResponse, type TenantSummary } from '@/api/me-api'
import { TenantContext } from '@/components/layout/tenant-context'
import { MAX_PEOPLE } from '@/features/hr/shared/bulk-limits'
import { addIds, useSelection } from './use-selection'

const ids = (from: number, count: number) => Array.from({ length: count }, (_, i) => `id-${from + i}`)

describe('addIds', () => {
  it('AC-53.6 adds each id once and stops at 500', () => {
    expect(addIds(['id-1'], ['id-1', 'id-2'])).toEqual(['id-1', 'id-2'])
    const full = addIds(ids(0, 490), ids(490, 20))
    expect(full).toHaveLength(MAX_PEOPLE)
    expect(full.at(-1)).toBe('id-499')
    expect(addIds(full, ['extra'])).toEqual(full)
  })
})

/** Mounts the list's selection as a page does that opens while `me` holds this access version. */
function openUnder(client: QueryClient, accessVersion: string) {
  const active = { id: 'company', accessVersion } as TenantSummary
  client.setQueryData(meQueryOptions.queryKey, { tenants: [active] } as MeResponse)
  const wrapper = ({ children }: Readonly<{ children: ReactNode }>) => (
    <QueryClientProvider client={client}>
      <TenantContext value={{ tenants: [active], active }}>{children}</TenantContext>
    </QueryClientProvider>
  )
  return renderHook(() => useSelection(), { wrapper })
}

describe('useSelection', () => {
  it('AC-53.3 keeps the selection for a page that opens under the same access', () => {
    const client = new QueryClient()
    const first = openUnder(client, 'v1')
    act(() => first.result.current.add(['id-1', 'id-2']))
    first.unmount()

    expect(openUnder(client, 'v1').result.current.ids).toEqual(['id-1', 'id-2'])
  })

  it('AC-55.25 starts empty when the access changed while no list was open', () => {
    const client = new QueryClient()
    const first = openUnder(client, 'v1')
    act(() => first.result.current.add(['id-1', 'id-2']))
    first.unmount()

    const { result } = openUnder(client, 'v2')
    expect(result.current.ids).toEqual([])
    act(() => result.current.add(['id-3']))
    expect(result.current.ids).toEqual(['id-3'])
  })
})
