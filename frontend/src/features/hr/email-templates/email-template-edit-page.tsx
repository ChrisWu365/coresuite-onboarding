import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { ArrowLeft } from 'lucide-react'
import { emailTemplateDetailKey } from '@/api/query-keys'
import { ApiFieldError } from '@/api/api-field-error'
import { LoadError } from '@/features/hr/shared/load-error'
import { EmailTemplateForm } from './email-template-form'
import { getEmailTemplate } from './email-templates-api'

export function EmailTemplateEditPage({ templateKey }: Readonly<{ templateKey: string }>) {
  const query = useQuery({ queryKey: emailTemplateDetailKey(templateKey), queryFn: () => getEmailTemplate(templateKey) })
  const notFound = query.error instanceof ApiFieldError && query.error.status === 404

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <Link to="/email-templates" className="inline-flex items-center gap-1 text-sm text-indigo-600">
        <ArrowLeft className="size-4" />
        Back to email templates
      </Link>
      {query.isPending && <p className="p-12 text-center text-sm text-slate-600">Loading…</p>}
      {query.isError && !query.data && (
        <LoadError
          message={notFound ? 'Email template not found' : 'Could not load the email template.'}
          onRetry={notFound ? undefined : () => void query.refetch()}
        />
      )}
      {query.data && <EmailTemplateForm template={query.data} reload={async () => (await query.refetch()).data} />}
    </div>
  )
}
