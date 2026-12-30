import type { SiteChoice } from './members-api'

/** The names of a limit's sites in the server's order, inactive ones marked (AC-55.19). */
export function siteNames(siteIds: readonly string[], sites: readonly SiteChoice[]): string {
  return sites
    .filter((site) => siteIds.includes(site.id))
    .map((site) => (site.isActive ? site.name : `${site.name} (inactive)`))
    .join(', ')
}
