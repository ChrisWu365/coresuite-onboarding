import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { meQueryOptions, onTenantAccessLost, type AccessLostReason, type MeResponse } from '@/api/me-api'

export type AccessLost = Readonly<{ tenantId: string; reason: AccessLostReason }>

// After `me` has said "access" the server and `me` disagree for a moment at most; do not ask again for every failing request.
const calmMs = 5000

/**
 * AC-37.10: an admin request of the open company was refused because it lost access. Asks `me` again (once, however many
 * requests fail at the same time) and reports the loss unless `me` says there is access after all. When `me` cannot be
 * asked the 403 itself is the proof, so the page is replaced all the same.
 */
export function useAccessLost(activeId: string | undefined): AccessLost | undefined {
  const queryClient = useQueryClient()
  const [lost, setLost] = useState<AccessLost>()
  const active = useRef(activeId)
  const checking = useRef(false)
  const calmUntil = useRef(0)
  const reported = useRef(false)

  useEffect(() => {
    active.current = activeId
  }, [activeId])

  useEffect(
    () =>
      onTenantAccessLost((reason) => {
        const tenantId = active.current
        if (!tenantId || reported.current || checking.current || Date.now() < calmUntil.current) return
        checking.current = true
        void (async () => {
          try {
            await queryClient.refetchQueries({ queryKey: meQueryOptions.queryKey, exact: true })
            const state = queryClient.getQueryState<MeResponse>(meQueryOptions.queryKey)
            const answered = state?.status === 'success' ? state.data?.tenants.find((tenant) => tenant.id === tenantId) : undefined
            if (answered?.hasAccess) calmUntil.current = Date.now() + calmMs
            else {
              reported.current = true // a request that fails later, after the page is replaced, is not asked about again
              setLost({ tenantId, reason })
            }
          } finally {
            checking.current = false
          }
        })()
      }),
    [queryClient],
  )

  return lost
}
