import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { DashboardPanel } from './dashboard-panel'
import { getOnboarding, onboardingKey } from './dashboard-api'

const badge = 'inline-flex rounded-full border px-2.5 py-0.5 text-xs font-medium'
const amber = `${badge} border-amber-200 bg-amber-50 text-amber-700`
const green = `${badge} border-emerald-200 bg-emerald-50 text-emerald-700`

export function OnboardingPanel() {
  const query = useQuery({ queryKey: onboardingKey, queryFn: getOnboarding })
  return (
    <DashboardPanel
      title="Onboarding"
      query={query}
      isEmpty={(items) => items.length === 0}
      emptyMessage="No employees are onboarding."
    >
      {(items) => (
        <ul className="flex flex-col gap-3 text-sm">
          {items.map((employee) => (
            <li key={employee.id} className="flex flex-col gap-1">
              <Link to="/employees/$employeeId" params={{ employeeId: employee.id }} className="font-medium text-indigo-600 hover:underline">
                {employee.fullName}
              </Link>
              <div className="flex flex-wrap gap-1.5">
                <span className={amber}>Contract: {employee.latestContractStatus ?? 'None'}</span>
                <span className={amber}>H&amp;S: {Number(employee.hsPendingCount)} Pending</span>
                <span className={amber}>Sites: {Number(employee.activeSiteCount)}</span>
                {employee.readyToActivate && <span className={green}>Ready to activate</span>}
              </div>
            </li>
          ))}
        </ul>
      )}
    </DashboardPanel>
  )
}
