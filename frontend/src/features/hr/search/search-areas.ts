import type { PermissionKey } from '@/api/me-api'
import { useTenants } from '@/components/layout/tenant-context'

const areas = [
  { key: 'employees', permission: 'employees.read', title: 'Employees' },
  { key: 'candidates', permission: 'candidates.read', title: 'Candidates' },
  { key: 'sites', permission: 'sites.read', title: 'Sites' },
  { key: 'hsDocuments', permission: 'hs.read', title: 'H&S documents' },
  { key: 'contractTemplates', permission: 'contract_templates.read', title: 'Contract templates' },
] as const satisfies readonly { key: string; permission: PermissionKey; title: string }[]

export type SearchArea = (typeof areas)[number]

/** AC-59.1: the areas the member may read in the open company. Display only: the server decides what it answers. */
export function useSearchAreas(): readonly SearchArea[] {
  const held = useTenants()?.active.permissions
  return areas.filter((area) => held?.includes(area.permission))
}

/** "Search employees, sites, H&S documents". */
export function searchLabel(held: readonly SearchArea[]) {
  const names = held.map((area) => (area.key === 'hsDocuments' ? area.title : area.title.toLowerCase()))
  return `Search ${names.join(', ')}`
}

/** Whether a person can be found, so that the hint about email addresses means something. */
export const searchesPeople = (held: readonly SearchArea[]) => held.some((area) => area.key === 'employees' || area.key === 'candidates')
