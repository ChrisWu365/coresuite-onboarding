import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { ApiFieldError } from '@/api/api-field-error'
import { PlatformApiError } from '@/api/platform-api-error'
import { NativeSelect } from '@/components/ui/native-select'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { formatNzDate } from '@/features/hr/shared/format-date-time'
import { codeRefusal, oneTimeCode, useSendOnce } from '@/features/hr/shared/one-time-code'
import { Field, TextField } from '@/features/hr/shared/text-field'
import { deletionReasons, waitingDays } from './deletion-text'
import type { DialogProps } from './dialog-props'
import { scheduleDeletion, type DeletionReason, type TenantDetail } from './platform-api'

const reasons = Object.keys(deletionReasons) as DeletionReason[]
const schema = z.object({
  reason: z.string().pipe(z.enum(reasons, { error: 'Choose a reason.' })),
  companyName: z.string().min(1, 'Type the name of the company.'),
  code: oneTimeCode,
})
const fields = ['reason', 'companyName', 'code'] as const

// The company is not what the page shows: changed by someone else, or already leaving.
const outdated = (error: unknown) => error instanceof PlatformApiError && (error.stale || error.reason === 'tenant_leaving')

/** AC-60.1, AC-60.2: reason, the typed name and a new code. A confirmation: it does not ask before closing (AC-48.14). */
export function DeleteCompanyDialog({ company, onClose, onDone, onStale }: DialogProps) {
  const form = useForm({ resolver: zodResolver(schema), defaultValues: { reason: '', companyName: '', code: '' } })
  const { errors, isSubmitting } = form.formState
  const sendOnce = useSendOnce()
  const [day] = useState(() => formatNzDate(new Date(Date.now() + waitingDays * 86_400_000).toISOString()))

  const submit = form.handleSubmit(async (values) => {
    try {
      onDone(await scheduleDeletion(company.id, { ...values, version: company.version }))
    } catch (error) {
      if (outdated(error)) return onStale()
      const fieldErrors = error instanceof ApiFieldError ? error.fieldErrors : {}
      const rejected = fields.filter((field) => fieldErrors[field]?.[0])
      for (const field of rejected) form.setError(field, { message: fieldErrors[field]![0] })
      if (rejected.length === 0) form.setError('root', { message: codeRefusal(error) })
    }
  })

  return (
    <FormDialog
      title={`Delete ${company.name}?`}
      description={`The company closes now for everyone. On ${day} its people, agreements, files, emails, members and history are deleted. That cannot be undone.`}
      confirmLabel="Close and delete in 90 days"
      busyLabel="Close and delete in 90 days"
      cancelLabel="Keep the company"
      tone="danger"
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={false}
      onClose={onClose}
      onSubmit={(event) => sendOnce(event, submit)}
    >
      <Facts company={company} />
      <Field id="deletion-reason" label="Reason" error={errors.reason?.message}>
        <NativeSelect id="deletion-reason" aria-invalid={!!errors.reason} aria-describedby={errors.reason ? 'deletion-reason-error' : undefined} {...form.register('reason')}>
          <option value="">Choose a reason</option>
          {reasons.map((reason) => (
            <option key={reason} value={reason}>
              {deletionReasons[reason]}
            </option>
          ))}
        </NativeSelect>
      </Field>
      <TextField id="deletion-name" label={`Type the company name to confirm: ${company.name}`} autoComplete="off" registration={form.register('companyName')} error={errors.companyName?.message} />
      <TextField
        id="deletion-code"
        label="6-digit code of your authenticator app"
        inputMode="numeric"
        autoComplete="one-time-code"
        registration={form.register('code')}
        error={errors.code?.message}
      />
      <p className="text-xs text-muted-foreground">We email every member the date and how an owner can export the data.</p>
      {isSubmitting && (
        <p role="status" className="text-[13px] text-muted-foreground">
          Checking the code…
        </p>
      )}
    </FormDialog>
  )
}

function Facts({ company }: Readonly<{ company: TenantDetail }>) {
  const facts = [
    ['Company', company.name],
    ['Company id', company.id],
    ['Created', formatNzDate(company.createdAt)],
    ['Members', String(company.activeMembers)],
  ]
  return (
    <dl className="grid grid-cols-2 gap-x-6 gap-y-3">
      {facts.map(([label, value]) => (
        <div key={label} className="flex flex-col gap-0.5">
          <dt className="text-xs text-muted-foreground">{label}</dt>
          <dd className="font-medium text-foreground [overflow-wrap:anywhere]">{value}</dd>
        </div>
      ))}
    </dl>
  )
}
