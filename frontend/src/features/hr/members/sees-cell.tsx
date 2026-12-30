import { Badge } from '@/components/ui/badge'
import type { SiteChoice } from './members-api'
import { siteNames } from './site-names'

type Props = Readonly<{ siteLimited: boolean; siteIds: readonly string[]; sites: readonly SiteChoice[] }>

/** AC-55.1: whom a member, or an invited one, sees. */
export function SeesCell({ siteLimited, siteIds, sites }: Props) {
  if (!siteLimited) return <>All sites</>
  return (
    <span className="flex flex-wrap items-center gap-2 whitespace-normal">
      <Badge tone="info">Limited</Badge>
      <span>{siteIds.length === 0 ? 'No sites: sees nobody' : siteNames(siteIds, sites)}</span>
    </span>
  )
}
