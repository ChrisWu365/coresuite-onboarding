import { Link } from '@tanstack/react-router'
import { UserCheck } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { EmptyState } from '@/components/ui/empty-state'
import { notAssignedSite } from '@/features/hr/shared/not-assigned-site'
import { NobodyAtSites } from '@/features/hr/shared/site-limit'

export function ImportLink({ size }: Readonly<{ size?: 'sm' }>) {
  return (
    <Button asChild variant="secondary" size={size}>
      <Link to="/app/employees/import">Import employees</Link>
    </Button>
  )
}

type Props = Readonly<{ site: string; counts: (number | string)[]; mayImport: boolean; siteLimited: boolean }>

/** Nothing to list and no search or task: an empty company, or nobody for this tab and site. */
export function NoEmployees({ site, counts, mayImport, siteLimited }: Props) {
  if (!site && counts.every((count) => Number(count) === 0)) {
    // AC-55.24: nobody at their sites says nothing about the company.
    if (siteLimited) return <NobodyAtSites />
    const description = mayImport
      ? 'Employees appear here when you activate a worker, or when you import the people who already work for you.'
      : 'Employees appear here when you activate a worker.'
    return <EmptyState icon={UserCheck} title="No employees yet" description={description} action={mayImport && <ImportLink size="sm" />} />
  }
  const hint = 'Choose another status or site to see more employees.'
  if (site) {
    return <EmptyState icon={UserCheck} title={site === notAssignedSite ? 'No employees without a site' : 'No employees at this site'} description={hint} />
  }
  return <EmptyState icon={UserCheck} title="No employees with this status" description={hint} />
}
