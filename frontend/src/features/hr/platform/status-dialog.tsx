import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { cn } from 'cn'
import { Textarea } from '@/components/ui/textarea'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { statusLabel } from '@/features/hr/shared/status-badge'
import { Field } from '@/features/hr/shared/text-field'
import { showFailure, type DialogProps } from './dialog-props'
import { changeCompanyStatus, type TenantDetail, type TenantStatus } from './platform-api'

// A deletion, not this dialog, makes a company Leaving (AC-60.3).
type Target = Exclude<TenantStatus, 'Leaving'>
const isTarget = (status: TenantStatus): status is Target => status !== 'Leaving'

// AC-34.10: suspending needs a reason; any other change takes an optional note. Both are kept in the company's history (500 characters).
const schema = z
  .object({ status: z.enum(['Trial', 'Active', 'PastDue', 'Suspended']), reason: z.string().trim().max(500, 'At most 500 characters.') })
  .superRefine((value, context) => {
    if (value.status === 'Suspended' && !value.reason) context.addIssue({ code: 'custom', path: ['reason'], message: 'Give a reason for suspending.' })
  })
type Values = z.infer<typeof schema>

const confirmLabels: Record<Target, string> = { Trial: 'Change status', Active: 'Activate company', PastDue: 'Mark as past due', Suspended: 'Suspend company' }
const consequence = (target: Target, from: TenantStatus) =>
  target === 'Suspended'
    ? 'Members and portal links are blocked; emails wait.'
    : target === 'PastDue'
      ? 'Members keep working and see a payment warning.'
      : from === 'Suspended'
        ? 'Access is restored; nothing was changed.'
        : from === 'Trial'
          ? 'The trial ends; members keep working as before.'
          : 'The payment warning goes away.'

/** AC-34.11: only the changes the state machine allows from the current status are offered (`allowedStatuses`). A 409 for any other still lands in the alert. */
export function StatusDialog({ company, onClose, onDone, onStale }: DialogProps) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { status: firstTarget(company), reason: '' } })
  const { errors, isSubmitting, isDirty } = form.formState
  const target = useWatch({ control: form.control, name: 'status' })
  const suspending = target === 'Suspended'

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      onDone(await changeCompanyStatus(company.id, values.status, values.reason || null, company.version))
    } catch (error) {
      showFailure(form, error, ['reason'], onStale)
    }
  })

  return (
    <FormDialog
      title={`Change status of ${company.name}`}
      description={`Current status: ${statusLabel('tenant', company.status)}.`}
      confirmLabel={confirmLabels[target]}
      busyLabel="Saving…"
      tone={suspending ? 'danger' : 'primary'}
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      <div role="radiogroup" aria-label="New status" className="flex flex-col gap-2">
        {company.allowedStatuses
          .filter((status) => isTarget(status))
          .map((status) => (
          <button
            key={status}
            type="button"
            role="radio"
            aria-checked={status === target}
            disabled={isSubmitting}
            onClick={() => {
              form.setValue('status', status, { shouldDirty: true })
              form.clearErrors()
            }}
            className={cn('flex items-start gap-2.5 rounded-control border px-3 py-2.5 text-left', status === target ? 'border-accent bg-accent-soft' : 'border-border-strong bg-surface')}
          >
            <span aria-hidden="true" className={cn('mt-0.5 size-4 flex-none rounded-full border bg-surface', status === target ? 'border-[5px] border-accent' : 'border-border-strong')} />
            <span className="flex flex-col gap-0.5">
              <span className="font-medium text-foreground">{statusLabel('tenant', status)}</span>
              <span className="text-[13px] text-muted-foreground">{consequence(status, company.status)}</span>
            </span>
          </button>
        ))}
      </div>
      <Field id="status-reason" label={suspending ? 'Reason' : 'Note (optional)'} hint={suspending ? 'Kept in the company history.' : undefined} error={errors.reason?.message}>
        <Textarea id="status-reason" rows={suspending ? 3 : 2} maxLength={500} aria-invalid={!!errors.reason} aria-describedby={errors.reason ? 'status-reason-error' : undefined} {...form.register('reason')} />
      </Field>
    </FormDialog>
  )
}

const firstTarget = (company: TenantDetail): Target => company.allowedStatuses.find((status) => isTarget(status)) ?? 'Active'
