import { api } from '@/api/client'
import { DashboardApiError } from '@/api/dashboard-api-error'
import { dashboardQueryKey } from '@/api/query-keys'
import type { components } from '@/api/schema'

export type DashboardOverview = components['schemas']['DashboardOverviewResponse']
export type WorkforceSummary = components['schemas']['WorkforceSummary']
export type DashboardTask = components['schemas']['DashboardTask']
export type ActivityItem = components['schemas']['ActivityItem']
export type EmailOutboxKind = components['schemas']['EmailOutboxKind']
export type DashboardTaskKind = components['schemas']['DashboardTaskKind']

// The page has two independent queries: a failing activity request never blanks the overview, and Retry refetches only its own.
export const overviewKey = [...dashboardQueryKey, 'overview'] as const
export const activityKey = [...dashboardQueryKey, 'activity'] as const

export async function getOverview(): Promise<DashboardOverview> {
  const { data, error, response } = await api.GET('/api/admin/dashboard/overview')
  if (data) return data
  throw new DashboardApiError(error, response.status)
}

export async function getActivity(): Promise<ActivityItem[]> {
  const { data, error, response } = await api.GET('/api/admin/dashboard/activity')
  if (data) return data
  throw new DashboardApiError(error, response.status)
}
