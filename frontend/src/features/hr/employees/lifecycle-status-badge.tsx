import type { LifecycleStatus } from '@/api/employees-list-api'

const badgeBase = 'inline-flex rounded-full border px-2.5 py-0.5 text-xs font-medium'
const amber = 'border-amber-200 bg-amber-50 text-amber-700'

const styles: Record<LifecycleStatus, { label: string; className: string }> = {
  OnboardingInProgress: { label: 'Onboarding in progress', className: amber },
}

export function lifecycleLabel(status: LifecycleStatus): string {
  return styles[status].label
}

export function LifecycleStatusBadge({ status }: Readonly<{ status: LifecycleStatus }>) {
  const { label, className } = styles[status]
  return <span className={`${badgeBase} ${className}`}>{label}</span>
}
