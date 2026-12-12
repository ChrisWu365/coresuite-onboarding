import { describe, expect, it } from 'vitest'
import type { Employee } from '@/api/employees-list-api'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'
import { filterEmployees } from './employee-filter'

const site = (id: string) => ({ siteId: id, siteName: `Site ${id}` })
const make = (name: string, lifecycleStatus: Employee['lifecycleStatus'], sites: string[] = [], over: Partial<Employee> = {}): Employee => ({
  id: name,
  fullName: name,
  email: `${name.toLowerCase()}@example.com`,
  positionTitle: 'Chef',
  lifecycleStatus,
  startDate: null,
  createdAt: '2026-12-01T00:00:00Z',
  activeSites: sites.map(site),
  ...over,
})

const people = [
  make('Ana', 'Active', ['a']),
  make('Ben', 'Active', ['b'], { positionTitle: 'Cleaner' }),
  make('Cy', 'OnboardingInProgress'),
  make('Di', 'OffboardingInProgress', ['a', 'b']),
  make('Ed', 'Inactive'),
]
const none = { search: '', siteId: '' }

describe('filterEmployees', () => {
  it('AC-22.1 Current holds every employee who is not Inactive; each status tab holds its own', () => {
    expect(filterEmployees(people, { ...none, tab: 'Current' }).rows.map((e) => e.fullName)).toEqual(['Ana', 'Ben', 'Cy', 'Di'])
    expect(filterEmployees(people, { ...none, tab: 'Inactive' }).rows.map((e) => e.fullName)).toEqual(['Ed'])
    expect(filterEmployees(people, { ...none, tab: 'OnboardingInProgress' }).rows.map((e) => e.fullName)).toEqual(['Cy'])
  })

  it('AC-22.1 counts every tab from the one loaded list', () => {
    expect(filterEmployees(people, { ...none, tab: 'Current' }).counts).toEqual({
      Current: 4,
      Active: 2,
      OnboardingInProgress: 1,
      OffboardingInProgress: 1,
      Inactive: 1,
    })
  })

  it('AC-22.2 search matches name, email or position, case-insensitively and trimmed, and the counts follow it', () => {
    const byPosition = filterEmployees(people, { tab: 'Current', siteId: '', search: ' CLEANER ' })
    expect(byPosition.rows.map((e) => e.fullName)).toEqual(['Ben'])
    expect(byPosition.counts).toMatchObject({ Current: 1, Active: 1, OnboardingInProgress: 0, Inactive: 0 })
    expect(filterEmployees(people, { tab: 'Current', siteId: '', search: 'ana@' }).rows.map((e) => e.fullName)).toEqual(['Ana'])
  })

  it('AC-22.2 the site filter keeps employees with an active assignment there, and the counts follow it', () => {
    const atA = filterEmployees(people, { tab: 'Current', search: '', siteId: 'a' })
    expect(atA.rows.map((e) => e.fullName)).toEqual(['Ana', 'Di'])
    expect(atA.counts).toMatchObject({ Current: 2, Active: 1, OffboardingInProgress: 1, Inactive: 0 })
  })

  it('AC-22.2 "Not assigned" keeps employees without an active site, and combines with search', () => {
    const unassigned = filterEmployees(people, { tab: 'Current', search: '', siteId: notAssignedSite })
    expect(unassigned.rows.map((e) => e.fullName)).toEqual(['Cy'])
    expect(unassigned.counts).toMatchObject({ Current: 1, Inactive: 1 })
    expect(filterEmployees(people, { tab: 'Current', search: 'zzz', siteId: notAssignedSite }).rows).toEqual([])
  })

  it('AC-22.1 keeps the order the server sent', () => {
    expect(filterEmployees([...people].reverse(), { ...none, tab: 'Active' }).rows.map((e) => e.fullName)).toEqual(['Ben', 'Ana'])
  })
})
