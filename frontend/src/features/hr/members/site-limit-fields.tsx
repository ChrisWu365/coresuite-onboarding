import type { PermissionKey } from '@/api/me-api'
import { Alert } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import type { MemberRole, SiteChoice, SiteLimit } from './members-api'

// What a limit can leave of a role (slice 55, gate decision 5), in words.
const phrases: ReadonlyArray<readonly [PermissionKey, string]> = [
  ['employees.read', 'see employees'],
  ['sites.read', 'see sites'],
  ['hs.read', 'see H&S documents'],
  ['hs.manage', 'assign H&S documents and email H&S links'],
]

function keeps(role: MemberRole): string {
  const held = phrases.filter(([permission]) => role.siteLimitPermissions.includes(permission)).map(([, phrase]) => phrase)
  const last = held.pop()
  if (last === undefined) return 'see nothing'
  return held.length ? `${held.join(', ')} and ${last}` : last
}

type Props = Readonly<{
  /** The chosen role; undefined while none is chosen. */
  role: MemberRole | undefined
  sites: readonly SiteChoice[]
  value: SiteLimit
  onChange: (value: SiteLimit) => void
  /** The server's message about the sites. */
  error: string | undefined
}>

/** AC-55.1, 55.5, 55.7: everybody or some sites; with a limit, what the role keeps. An Owner is never limited (AC-55.3). */
export function SiteLimitFields({ role, sites, value, onChange, error }: Props) {
  if (role?.limitable === false) return <p className="text-body">An owner always sees everyone.</p>
  const { siteLimited, siteIds } = value
  const toggle = (id: string) =>
    onChange({ siteLimited, siteIds: siteIds.includes(id) ? siteIds.filter((other) => other !== id) : [...siteIds, id] })

  return (
    <div className="flex flex-col gap-3">
      <fieldset className="flex flex-col gap-1">
        <legend className="pb-1.5 font-medium text-foreground">People this member sees</legend>
        {[false, true].map((some) => (
          <label key={String(some)} className="flex min-h-9 items-center gap-2">
            <input type="radio" name="site-limit" className="size-4 accent-accent" checked={siteLimited === some} onChange={() => onChange({ siteLimited: some, siteIds })} />
            {some ? 'Only people at these sites' : 'People at all sites, and people without a site'}
          </label>
        ))}
      </fieldset>
      {siteLimited && (
        <>
          <fieldset className="flex max-h-48 flex-col overflow-y-auto pl-6">
            <legend className="sr-only">Sites</legend>
            {sites.map((site) => (
              <label key={site.id} className="flex min-h-9 items-center gap-2">
                <input type="checkbox" className="size-4 accent-accent" checked={siteIds.includes(site.id)} onChange={() => toggle(site.id)} />
                {site.name} {!site.isActive && <Badge tone="neutral">Inactive</Badge>}
              </label>
            ))}
            {sites.length === 0 && <p className="text-muted-foreground">There are no sites yet.</p>}
          </fieldset>
          {error && (
            <p role="alert" className="text-xs font-medium text-danger">
              {error}
            </p>
          )}
          {siteIds.length === 0 && (
            <Alert tone="warning" title="No site chosen">
              This member will see nobody until you choose a site.
            </Alert>
          )}
          {role && (
            <div className="flex flex-col gap-1 rounded-control bg-subtle p-3 text-[13px]">
              <span className="font-semibold text-foreground">With a limit, the role {role.name} can only</span>
              <span className="text-body">{keeps(role)}</span>
              <span className="text-muted-foreground">Everything else in the role is switched off: candidates, contracts, pay, personal details, emails, members and settings.</span>
            </div>
          )}
        </>
      )}
    </div>
  )
}
