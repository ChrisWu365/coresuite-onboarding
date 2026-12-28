import { useQuery } from '@tanstack/react-query'
import { Link, useNavigate } from '@tanstack/react-router'
import { Mail } from 'lucide-react'
import { emailTemplatesQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { ClickableRow } from '@/components/ui/clickable-row'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { listEmailTemplates, type EmailTemplate } from './email-templates-api'
import { Loading } from '@/components/ui/loading'

export function EmailTemplatesPage() {
  const navigate = useNavigate()
  const templates = useQuery({ queryKey: emailTemplatesQueryKey, queryFn: listEmailTemplates })
  const data = templates.data

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title="Email templates" />
      <Card>
        {templates.isPending && <Loading>Loading the email templates…</Loading>}
        {templates.isError && !data && (
          <LoadError message="Could not load the email templates." onRetry={() => void templates.refetch()} />
        )}
        {data?.length === 0 && <EmptyState icon={Mail} title="No email templates." />}
        {data && data.length > 0 && (
          <Table>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>Template</TableHead>
                <TableHead>Subject</TableHead>
                <TableHead>Last edit</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {data.map((template) => (
                <ClickableRow key={template.key} onOpen={() => void navigate({ to: '/app/email-templates/$key', params: { key: template.key } })}>
                  <TableCell>
                    <div className="flex flex-col">
                      <Link
                        to="/app/email-templates/$key"
                        params={{ key: template.key }}
                        className="font-medium text-foreground hover:text-accent"
                      >
                        {template.name}
                      </Link>
                      {/* The default layout has no subject: it wraps every other email. */}
                      {template.subject === null && <span className="text-[13px] text-muted-foreground">Layout around every email</span>}
                    </div>
                  </TableCell>
                  <TableCell>{template.subject ?? <EmptyCell />}</TableCell>
                  <TableCell>{lastEdit(template)}</TableCell>
                </ClickableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </Card>
    </div>
  )
}

function lastEdit(template: EmailTemplate) {
  if (!template.editedAt) return <span className="text-muted-foreground">Predefined</span>
  return `${formatDateTime(template.editedAt)}${template.editedByEmail ? ` · ${template.editedByEmail}` : ''}`
}
