import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { ApiFieldError } from '@/api/api-field-error'
import { employeesQueryKey, setupStatusKey, sitesQueryKey } from '@/api/query-keys'
import { SiteApiError } from '@/api/site-api-error'
import type { Site } from '@/api/sites-list-api'
import { useActivationToggle } from '@/features/hr/shared/use-activation-toggle'
import { setSiteActive } from './sites-api'

/** The current assignments as the page knows them; absent for a member who cannot read employees. */
export type CurrentAssignments = Readonly<{ count: number | undefined; failed: boolean }>

const people = (count: number) => `${count} current ${count === 1 ? 'assignment' : 'assignments'}`

/**
 * Deactivate / Reactivate of a site. The dialog states how many assignments end and sends that number, so the server never
 * ends more than it showed: a different number is refused (409) and the dialog shows the new one and asks again (AC-47.26).
 */
export function useSiteDeactivation(site: Site | undefined, assignments: CurrentAssignments | undefined) {
  const queryClient = useQueryClient()
  // The number a refusal carried: newer than the page's.
  const [refused, setRefused] = useState<number>()
  const count = refused ?? assignments?.count
  // A member who cannot read employees has no number until the server gives one; anyone else waits for theirs.
  const unknown = assignments !== undefined && count === undefined
  const id = site?.id ?? ''
  // Ending assignments changes the site's assignment list and the employees' current sites too.
  const refresh = () => Promise.all([queryClient.invalidateQueries({ queryKey: sitesQueryKey }), queryClient.invalidateQueries({ queryKey: employeesQueryKey }), queryClient.invalidateQueries({ queryKey: setupStatusKey })])

  async function deactivate() {
    try {
      await setSiteActive(id, false, !!count, count)
    } catch (error) {
      if (!(error instanceof SiteApiError) || error.activeAssignmentCount === undefined) throw error
      setRefused(error.activeAssignmentCount)
      const message =
        count === undefined ? 'This site has current assignments. Check the number before you continue.' : 'The number of assignments has changed. Check it again before you continue.'
      throw new ApiFieldError({ errors: { status: [message] } }, 409)
    }
    await refresh()
  }

  const description = (
    <span className="flex flex-col gap-2">
      {unknown && <span>{assignments.failed ? 'Could not load the number of assignments. Close this and reload the page.' : 'Loading the assignments…'}</span>}
      {count !== undefined && count > 0 && (
        <span>
          <strong>{people(count)}</strong> will end today. The people keep their other sites.
        </span>
      )}
      {count === 0 && <span>Nobody is assigned to this site now.</span>}
      <span>No one can be assigned to it until it is reactivated.</span>
    </span>
  )

  return useActivationToggle({
    name: site?.name ?? '',
    isActive: site?.isActive ?? false,
    refresh,
    reactivate: () => setSiteActive(id, true),
    confirm: { description, confirmLabel: count ? 'Deactivate and end assignments' : 'Deactivate', disabled: unknown, deactivate },
    onOpen: () => setRefused(undefined),
  })
}
