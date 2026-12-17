import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef } from 'react'
import { meQueryOptions, onPermissionDenied } from '@/api/me-api'

// A request that is refused while `me` still says "allowed" is a disagreement for a moment at most; do not ask again for every one.
const calmMs = 5000

/**
 * AC-31.21: an action was refused with `permission_denied`, so the role changed since `me` was read. Asks `me` again (once,
 * however many requests fail at the same time), and the menu, the buttons and the page guard follow the new permissions.
 * Nothing else on the page is touched: the failed action shows its own message.
 */
export function usePermissionRefresh() {
  const queryClient = useQueryClient()
  const checking = useRef(false)
  const calmUntil = useRef(0)

  useEffect(
    () =>
      onPermissionDenied(() => {
        if (checking.current || Date.now() < calmUntil.current) return
        checking.current = true
        void (async () => {
          try {
            await queryClient.refetchQueries({ queryKey: meQueryOptions.queryKey, exact: true })
          } finally {
            calmUntil.current = Date.now() + calmMs
            checking.current = false
          }
        })()
      }),
    [queryClient],
  )
}
