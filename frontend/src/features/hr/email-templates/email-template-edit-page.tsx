import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { emailTemplateDetailKey } from '@/api/query-keys'
import { ApiFieldError } from '@/api/api-field-error'
import { PageHeader } from '@/components/layout/page-header'
import { LoadError } from '@/components/ui/load-error'
import { EmailTemplateForm } from './email-template-form'
import { getEmailTemplate } from './email-templates-api'
import { Loading } from '@/components/ui/loading'

export function EmailTemplateEditPage({ templateKey }: Readonly<{ templateKey: string }>) {
  const query = useQuery({ queryKey: emailTemplateDetailKey(templateKey), queryFn: () => getEmailTemplate(templateKey) })
  const notFound = query.error instanceof ApiFieldError && query.error.status === 404
  const name = query.data?.name

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader
        title={name ?? 'Email template'}
        breadcrumb={[
          <Link key="list" to="/email-templates" className="text-accent hover:underline">
            Email templates
          </Link>,
          ...(name ? [<span key="current">{name}</span>] : []),
        ]}
      />
      {query.isPending && <Loading />}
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
