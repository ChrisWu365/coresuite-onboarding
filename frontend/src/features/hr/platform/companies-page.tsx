import { useQuery } from '@tanstack/react-query'
import { Building2, Plus } from 'lucide-react'
import { useState } from 'react'
import { PageHeader } from '@/components/layout/page-header'
import { PlatformRefused } from '@/components/layout/platform-refused'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { PlatformApiError } from '@/api/platform-api-error'
import { CompaniesTable } from './companies-table'
import { DeletedCompaniesCard } from './deleted-companies-card'
import { NewCompanySheet } from './new-company-sheet'
import { companiesKey, listCompanies } from './platform-api'

/** AC-34.9: every company of the installation, and the way to create one. */
export function CompaniesPage() {
  const companies = useQuery({ queryKey: companiesKey, queryFn: listCompanies })
  const [creating, setCreating] = useState(false)

  if (companies.error instanceof PlatformApiError && companies.error.refused) return <PlatformRefused />
  const list = companies.data
  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Companies"
        meta={list && <span className="text-[13px] text-muted-foreground">{list.length} {list.length === 1 ? 'company' : 'companies'}</span>}
        actions={
          list && (
            <Button onClick={() => setCreating(true)}>
              <Plus className="size-4" />
              New company
            </Button>
          )
        }
      />
      {companies.isPending && <Loading>Loading companies…</Loading>}
      {companies.isError && <LoadError message="Could not load the companies." onRetry={() => void companies.refetch()} />}
      {list && (
        <Card>
          {list.length === 0 ? (
            <EmptyState icon={Building2} title="No companies yet" description="Create the first company to get started." />
          ) : (
            <CompaniesTable companies={list} />
          )}
        </Card>
      )}
      <DeletedCompaniesCard />
      {creating && <NewCompanySheet onClose={() => setCreating(false)} />}
    </div>
  )
}
