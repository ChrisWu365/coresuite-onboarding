import type { ImportColumn, ImportPreview, ImportRow } from './employee-import-api'

/** The headings of the template, as the server writes and reads them. */
export const columnLabels: Record<ImportColumn, string> = {
  FullName: 'Full name',
  Email: 'Email',
  PositionTitle: 'Position',
  StartDate: 'Start date',
  Phone: 'Phone',
  DateOfBirth: 'Date of birth',
  Address: 'Address',
  EmergencyContactName: 'Emergency contact name',
  EmergencyContactPhone: 'Emergency contact phone',
  EmergencyContactRelationship: 'Emergency contact relationship',
  SiteName: 'Site',
  SiteStartDate: 'Site start date',
}

export const people = (count: number | string) => `${Number(count)} ${Number(count) === 1 ? 'person' : 'people'}`

export function summaryText({ toImport, skipped, withErrors }: ImportPreview): string {
  const parts = [people(toImport)]
  if (Number(skipped)) parts.push(`${Number(skipped)} skipped`)
  if (Number(withErrors)) parts.push(`${Number(withErrors)} to fix`)
  return parts.join('; ')
}

export function ignoredText(columns: readonly string[]): string {
  const names = columns.map((column) => `“${column}”`).join(', ')
  return columns.length === 1 ? `Column ${names}: it is not part of the template.` : `Columns ${names}: they are not part of the template.`
}

export type RowFilter = 'all' | 'in' | 'fix' | 'skip'

export const inFilter: Record<RowFilter, (row: ImportRow) => boolean> = {
  all: () => true,
  in: (row) => row.outcome === 'Import',
  fix: (row) => row.outcome === 'Error',
  skip: (row) => row.outcome === 'AlreadyEmployed' || row.outcome === 'FormerEmployee',
}

const siteKey = (name: string) => name.trim().replace(/\s+/g, ' ').toLowerCase()

/** Whether the site of this row is one the import creates. */
export function createsSite(row: ImportRow, newSites: ImportPreview['newSites']): boolean {
  if (row.outcome !== 'Import' || !row.siteName) return false
  const key = siteKey(row.siteName)
  return newSites.some((site) => siteKey(site.name) === key)
}
