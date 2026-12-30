import { linkOptions } from '@tanstack/react-router'
import type { StatusKind } from '@/features/hr/shared/status-badge'
import type { components } from '@/api/schema'
import type { SearchResponse } from './search-api'

type Schemas = components['schemas']

export type Badge =
  | { kind: Extract<StatusKind, 'employee'>; status: Schemas['LifecycleStatus'] }
  | { kind: Extract<StatusKind, 'candidate'>; status: Schemas['CandidateStatus'] }
  | { kind: Extract<StatusKind, 'activation'>; status: 'Active' | 'Inactive' }

/** A result is a record (with an address of its own) or a link to a list, which takes the answered text. */
export type SearchOption = Readonly<{ key: string; name: string; sub?: string; badge?: Badge; target: SearchTarget }>

export type SearchGroup = Readonly<{ title: string; rows: readonly SearchOption[]; links: readonly SearchOption[] }>

export type SearchTarget = ReturnType<typeof targets>[keyof ReturnType<typeof targets>]

function targets(id: string, text: string, inactive: boolean) {
  return {
    employee: linkOptions({ to: '/app/employees/$employeeId', params: { employeeId: id } }),
    candidate: linkOptions({ to: '/app/candidates/$candidateId', params: { candidateId: id } }),
    site: linkOptions({ to: '/app/sites/$siteId', params: { siteId: id } }),
    hsDocument: linkOptions({ to: '/app/hs-documents/$hsDocumentId', params: { hsDocumentId: id } }),
    contractTemplate: linkOptions({ to: '/app/contracts/$templateId', params: { templateId: id } }),
    currentEmployees: linkOptions({ to: '/app/employees', search: {}, state: { search: text } }),
    formerEmployees: linkOptions({ to: '/app/employees', search: { status: 'Inactive' }, state: { search: text } }),
    openCandidates: linkOptions({ to: '/app/candidates', search: {}, state: { search: text } }),
    finishedCandidates: linkOptions({ to: '/app/candidates', search: { tab: 'finished' }, state: { search: text } }),
    sites: linkOptions({ to: '/app/sites', search: { inactive: inactive || undefined }, state: { search: text } }),
    hsDocuments: linkOptions({ to: '/app/hs-documents' }),
    contractTemplates: linkOptions({ to: '/app/contracts' }),
  }
}

type Counted = NonNullable<SearchResponse[keyof SearchResponse]>

/** AC-59.8: links only when more matches than results show; each names exactly what its list will hold. */
function group<G extends Counted>(
  title: string,
  found: G | null,
  row: (item: G['items'][number]) => Omit<SearchOption, 'key'>,
  links: (current: number, past: number, shown: number) => (Omit<SearchOption, 'key'> | false)[],
): SearchGroup | undefined {
  if (!found || found.items.length === 0) return undefined
  const current = Number(found.current)
  const past = Number(found.past)
  const more = current + past > found.items.length
  return {
    title,
    rows: found.items.map((item) => ({ key: item.id, ...row(item) })),
    links: more ? links(current, past, found.items.length).filter((link) => link !== false).map((link) => ({ key: link.name, ...link })) : [],
  }
}

const count = (n: number, one: string, many: string) => `${n} ${n === 1 ? one : many}`

const activation = (isActive: boolean): Badge => ({ kind: 'activation', status: isActive ? 'Active' : 'Inactive' })

/** The answer as named groups. `text` is the text that was answered, which the links to lists carry. */
export function searchGroups(found: SearchResponse, text: string): SearchGroup[] {
  const list = targets('', text, Number(found.sites?.past ?? 0) > 0)
  const to = (id: string) => targets(id, text, false)
  return [
    group(
      'Employees',
      found.employees,
      (hit) => ({ name: hit.fullName, sub: hit.positionTitle, badge: { kind: 'employee', status: hit.lifecycleStatus }, target: to(hit.id).employee }),
      (current, past) => [
        current > 0 && { name: `Show ${count(current, 'current employee', 'current employees')}`, target: list.currentEmployees },
        past > 0 && { name: `Show ${count(past, 'former employee', 'former employees')}`, target: list.formerEmployees },
      ],
    ),
    group(
      'Candidates',
      found.candidates,
      (hit) => ({ name: hit.fullName, sub: hit.positionTitle, badge: { kind: 'candidate', status: hit.status }, target: to(hit.id).candidate }),
      (current, past) => [
        current > 0 && { name: `Show ${count(current, 'candidate', 'candidates')} in progress`, target: list.openCandidates },
        past > 0 && { name: `Show ${count(past, 'finished candidate', 'finished candidates')}`, target: list.finishedCandidates },
      ],
    ),
    group(
      'Sites',
      found.sites,
      (hit) => ({ name: hit.name, sub: hit.address, badge: activation(hit.isActive), target: to(hit.id).site }),
      (current, past) => [{ name: `Show ${count(current + past, 'site', 'sites')}`, target: list.sites }],
    ),
    group(
      'H&S documents',
      found.hsDocuments,
      (hit) => ({ name: hit.title, badge: activation(hit.isActive), target: to(hit.id).hsDocument }),
      (current, past, shown) => [{ name: `${shown} of ${current + past} shown. Open all H&S documents`, target: list.hsDocuments }],
    ),
    group(
      'Contract templates',
      found.contractTemplates,
      (hit) => ({ name: hit.title, badge: activation(hit.isActive), target: to(hit.id).contractTemplate }),
      (current, past, shown) => [{ name: `${shown} of ${current + past} shown. Open all contract templates`, target: list.contractTemplates }],
    ),
  ].filter((entry) => entry !== undefined)
}

/** The options in the order the arrows move through them. */
export const flatOptions = (groups: readonly SearchGroup[]) => groups.flatMap((entry) => [...entry.rows, ...entry.links])

export function resultsAnnouncement(found: SearchResponse, groups: readonly SearchGroup[]) {
  const shown = groups.reduce((sum, entry) => sum + entry.rows.length, 0)
  const total = Object.values(found).reduce((sum, area) => sum + (area ? Number(area.current) + Number(area.past) : 0), 0)
  if (total > shown) return `${shown} of ${total} results`
  return count(shown, 'result', 'results')
}
