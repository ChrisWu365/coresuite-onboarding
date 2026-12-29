import { Link, useNavigate } from '@tanstack/react-router'
import { ClickableRow } from '@/components/ui/clickable-row'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatNzDate } from '@/features/hr/shared/format-date-time'
import { deletionText } from './deletion-text'
import type { TenantListItem } from './platform-api'
import { TenantBadges, lastDayText } from './tenant-badges'

/** AC-34.9: name, status, last day, created date and active members; nothing about the people employed there. */
export function CompaniesTable({ companies }: Readonly<{ companies: readonly TenantListItem[] }>) {
  const navigate = useNavigate()
  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          <TableHead>Name</TableHead>
          <TableHead>Status</TableHead>
          <TableHead>Last day</TableHead>
          <TableHead>Created</TableHead>
          <TableHead>Members</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {companies.map((company) => (
          <ClickableRow key={company.id} onOpen={() => void navigate({ to: '/platform/$tenantId', params: { tenantId: company.id } })}>
            <TableCell className="font-medium text-foreground whitespace-normal [overflow-wrap:anywhere]">
              <Link to="/platform/$tenantId" params={{ tenantId: company.id }} className="hover:underline">
                {company.name}
              </Link>
            </TableCell>
            <TableCell>
              <TenantBadges company={company} />
            </TableCell>
            <TableCell>{company.status === 'Leaving' ? deletionText(company) : lastDayText(company.expiresOn)}</TableCell>
            <TableCell>{formatNzDate(company.createdAt)}</TableCell>
            <TableCell>{Number(company.activeMembers)}</TableCell>
          </ClickableRow>
        ))}
      </TableBody>
    </Table>
  )
}
