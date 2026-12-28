import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { SheetFooter } from '@/components/ui/sheet'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { useRefreshAfterAction } from '@/features/hr/shared/use-candidate-action'
import { TextField } from '@/features/hr/shared/text-field'
import { useDetailAccess } from '@/features/hr/shared/use-detail-access'
import { useReportUnsaved } from '@/components/unsaved/use-unsaved'
import { correctInvitation, type CandidateDetail, type IssuedLink } from './candidates-api'
import { correctDetailsSchema, type CorrectDetailsValues } from './correct-details-schema'

type Props = Readonly<{
  /** The sheet's place in the unsaved-input guard. */
  guard: Readonly<{ id: symbol }>
  candidate: CandidateDetail
  /** `link` is null when the email stayed the same. */
  onSaved: (link: IssuedLink | null, to: string) => void
  onPending: (pending: boolean) => void
  onConflict: (message: string) => void
  onCancel: () => void
}>

const fields = ['fullName', 'email', 'positionTitle', 'payRate', 'startDate'] as const

export function CorrectDetailsForm({ guard, candidate: c, onSaved, onPending, onConflict, onCancel }: Props) {
  const refresh = useRefreshAfterAction()
  // AC-46.18 / AC-46.35: the new link opens the agreement with the pay rate and whatever the candidate entered, so changing
  // the email needs `pay.read`, and all three permissions once details exist. The server answers 403 either way.
  const { pay: canSetPay, all } = useDetailAccess()
  let emailLockedReason: string | undefined
  if (c.hasEnteredDetails && !all) emailLockedReason = 'The candidate has already entered details. Changing the email needs access to personal, health and pay details.'
  else if (!canSetPay) emailLockedReason = 'Changing the email needs access to pay details, because the new link leads to the agreement with the pay rate.'
  const form = useForm<CorrectDetailsValues>({
    resolver: zodResolver(correctDetailsSchema),
    defaultValues: { fullName: c.fullName, email: c.email, positionTitle: c.positionTitle, payRate: '', startDate: c.startDate ?? '' },
  })
  const { errors, isSubmitting, isDirty } = form.formState
  useReportUnsaved(guard, isDirty)
  const email = useWatch({ control: form.control, name: 'email' })
  const emailChanged = email.trim().toLowerCase() !== c.email.toLowerCase()

  const onSubmit = form.handleSubmit(async ({ payRate, startDate, ...rest }) => {
    onPending(true)
    try {
      const saved = await correctInvitation(c.id, {
        ...rest,
        payRate: canSetPay && payRate.trim() ? Number(payRate) : null,
        startDate: startDate || null,
      })
      onSaved(saved.link, saved.candidate.email)
    } catch (error) {
      // A 409 under `email` is a duplicate address and stays in the form; one under `status` means the candidate moved on.
      if (error instanceof ApiFieldError && error.status === 409 && error.fieldErrors.status) onConflict(errorMessage(error))
      else showServerErrors(form, error, [...fields])
    } finally {
      onPending(false)
      refresh()
    }
  })

  return (
    <form onSubmit={(event) => void onSubmit(event)} noValidate className="flex flex-1 flex-col">
      <div className="flex flex-col gap-4 px-4">
        {errors.root && <Alert tone="danger" title={errors.root.message} />}
        <TextField id="correct-full-name" label="Preferred name" error={errors.fullName?.message} maxLength={100} registration={form.register('fullName')} />
        <TextField
          id="correct-email"
          label="Email"
          type="email"
          error={errors.email?.message}
          maxLength={320}
          hint={emailLockedReason}
          disabled={!!emailLockedReason}
          registration={form.register('email')}
        />
        {emailChanged && !errors.email && (
          <>
            <Alert tone="warning" title="The old link stops working">
              A new link is sent to the new address when you save.
            </Alert>
            {c.hasEnteredDetails && (
              <Alert tone="warning" title="The candidate has already entered details">
                They stay, and the new address can open them. If someone else filled them in, close this candidate and invite the right person instead.
              </Alert>
            )}
          </>
        )}
        <TextField id="correct-position" label="Job role" error={errors.positionTitle?.message} maxLength={200} registration={form.register('positionTitle')} />
        {canSetPay && (
          <TextField
            id="correct-pay-rate"
            label="Pay rate (NZD per hour, optional)"
            hint="Leave empty to keep the current pay rate."
            inputMode="decimal"
            maxLength={8}
            error={errors.payRate?.message}
            registration={form.register('payRate')}
          />
        )}
        <TextField id="correct-start-date" label="Start date" type="date" maxLength={10} error={errors.startDate?.message} registration={form.register('startDate')} />
        {isSubmitting && (
          <p role="status" className="text-sm text-muted-foreground">
            Saving…
          </p>
        )}
      </div>
      <SheetFooter>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Saving…' : 'Save changes'}
        </Button>
        <Button type="button" variant="secondary" disabled={isSubmitting} onClick={onCancel}>
          Cancel
        </Button>
      </SheetFooter>
    </form>
  )
}
