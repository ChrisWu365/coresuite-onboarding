import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { employeesQueryKey, sitesQueryKey } from '@/api/query-keys'
import { SiteApiError } from '@/api/site-api-error'
import type { Site } from '@/api/sites-list-api'
import { setSiteActive } from './sites-api'

type Variables = { site: Site; isActive: boolean; endActiveAssignments: boolean }

/**
 * Activates or deactivates a site. The server decides whether a deactivation needs confirmation (409 with the
 * number of active assignments): `confirmation` is then set, and `confirm` resends the call ending them.
 */
export function useSiteActive() {
  const queryClient = useQueryClient()
  const [confirmation, setConfirmation] = useState<{ site: Site; count: number }>()

  const mutation = useMutation({
    mutationFn: ({ site, isActive, endActiveAssignments }: Variables) =>
      setSiteActive(site.id, isActive, endActiveAssignments),
    onSuccess: () => {
      setConfirmation(undefined)
      // Ending assignments changes the site's assignment list and the employees' current sites too.
      return Promise.all([
        queryClient.invalidateQueries({ queryKey: sitesQueryKey }),
        queryClient.invalidateQueries({ queryKey: employeesQueryKey }),
      ])
    },
    onError: (error, { site, endActiveAssignments }) => {
      const count = error instanceof SiteApiError && !endActiveAssignments ? error.activeAssignmentCount : undefined
      setConfirmation(count === undefined ? undefined : { site, count })
    },
  })
  const { mutate, reset } = mutation

  return {
    setActive: (site: Site, isActive: boolean) => mutate({ site, isActive, endActiveAssignments: false }),
    confirmation,
    confirm: () => confirmation && mutate({ site: confirmation.site, isActive: false, endActiveAssignments: true }),
    cancel: () => {
      setConfirmation(undefined)
      reset()
    },
    pending: mutation.isPending,
    // A refusal that opens the confirmation dialog is not an error to report.
    failed: mutation.isError && !confirmation,
    error: confirmation ? undefined : mutation.error,
  }
}
