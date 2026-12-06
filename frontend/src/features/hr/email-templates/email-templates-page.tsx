import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Mail } from 'lucide-react'
import { emailTemplatesQueryKey } from '@/api/query-keys'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { LoadError } from '@/features/hr/shared/load-error'
import { listEmailTemplates, type EmailTemplate } from './email-templates-api'

const messageClass = 'p-12 text-center text-sm text-slate-600'

export function EmailTemplatesPage() {
  const templates = useQuery({ queryKey: emailTemplatesQueryKey, queryFn: listEmailTemplates })
  const data = templates.data

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-lg font-semibold">Email templates</h1>
      <section className="rounded-lg border border-slate-200/80 bg-white shadow-xs">
        {templates.isPending && <p className={messageClass}>Loading the email templates…</p>}
        {templates.isError && !data && (
          <LoadError message="Could not load the email templates." onRetry={() => void templates.refetch()} />
        )}
        {data?.length === 0 && (
          <div className="flex flex-col items-center gap-3 p-12 text-center">
            <Mail className="size-5 text-slate-400" />
            <p className="text-sm font-medium">No email templates.</p>
          </div>
        )}
        {data && data.length > 0 && (
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b border-slate-200/80 text-left text-xs font-medium text-slate-500">
                <th className="px-4 py-2">Template</th>
                <th className="px-4 py-2">Subject</th>
                <th className="px-4 py-2">Last edit</th>
              </tr>
            </thead>
            <tbody>
              {data.map((template) => (
                <tr key={template.key} className="border-b border-slate-100 last:border-0">
                  <td className="px-4 py-2">
                    <Link to="/email-templates/$key" params={{ key: template.key }} className="text-indigo-600">
                      {template.name}
                    </Link>
                  </td>
                  <td className="px-4 py-2">{template.subject ?? <EmptyCell />}</td>
                  <td className="px-4 py-2">{lastEdit(template)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>
    </div>
  )
}

function lastEdit(template: EmailTemplate) {
  if (!template.editedAt) return <span className="text-slate-600">Predefined</span>
  return `${formatDateTime(template.editedAt)}${template.editedByEmail ? ` · ${template.editedByEmail}` : ''}`
}
