import { api } from './client'
import { DashboardApiError } from './dashboard-api-error'
import type { components } from './schema'

export type SetupStatus = components['schemas']['SetupStatusResponse']

/** AC-48.1: which set-up steps are done. Here, not in a feature: the dashboard and the invitation form both read it. */
export async function getSetupStatus(): Promise<SetupStatus> {
  const { data, error, response } = await api.GET('/api/admin/dashboard/setup')
  if (data) return data
  throw new DashboardApiError(error, response.status)
}
