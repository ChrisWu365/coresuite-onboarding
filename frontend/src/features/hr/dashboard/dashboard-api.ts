import { api } from '@/api/client'
import { DashboardApiError } from '@/api/dashboard-api-error'
import type { components } from '@/api/schema'

export type ReviewQueue = components['schemas']['ReviewQueueResponse']
export type ActivationQueue = components['schemas']['ActivationQueueResponse']
export type SiteHeadcountItem = components['schemas']['SiteHeadcountItem']
export type ActivityItem = components['schemas']['ActivityItem']

// One key per panel: a Retry refetches only its own panel.
export const reviewQueueKey = ['dashboard', 'review-queue'] as const
export const activationQueueKey = ['dashboard', 'activation-queue'] as const
export const siteHeadcountKey = ['dashboard', 'site-headcount'] as const
export const activityKey = ['dashboard', 'activity'] as const

export async function getReviewQueue(): Promise<ReviewQueue> {
  const { data, error, response } = await api.GET('/api/admin/dashboard/review-queue')
  if (data) return data
  throw new DashboardApiError(error, response.status)
}

export async function getActivationQueue(): Promise<ActivationQueue> {
  const { data, error, response } = await api.GET('/api/admin/dashboard/activation-queue')
  if (data) return data
  throw new DashboardApiError(error, response.status)
}

export async function getSiteHeadcount(): Promise<SiteHeadcountItem[]> {
  const { data, error, response } = await api.GET('/api/admin/dashboard/site-headcount')
  if (data) return data
  throw new DashboardApiError(error, response.status)
}

export async function getActivity(): Promise<ActivityItem[]> {
  const { data, error, response } = await api.GET('/api/admin/dashboard/activity')
  if (data) return data
  throw new DashboardApiError(error, response.status)
}
