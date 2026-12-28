import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { nzToday } from '@/features/hr/shared/nz-today'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { useRefreshAfterAction } from '@/features/hr/shared/use-candidate-action'
import { closeCandidate, type CandidateDetail } from './candidates-api'
import { OutcomeFields } from './close-signed-fields'
import { closeSignedBody, closeSignedFields, closeSignedSchema, emptyCloseSigned, type CloseSignedValues } from './close-signed-schema'
import { outcomeLabels } from './closing-labels'

type Props = Readonly<{
  candidate: CandidateDetail
  onConflict: (message: string) => void
  onClose: () => void
}>

/** AC-46.7 / AC-46.11: records what happened to a candidate who has signed. It never says that the agreement ends. */
export function CloseSignedDialog({ candidate: c, onConflict, onClose }: Props) {
  const refresh = useRefreshAfterAction()
  const signedDay = c.signature ? nzToday(new Date(c.signature.signedAt)) : null
  const form = useForm<CloseSignedValues>({ resolver: zodResolver(closeSignedSchema(signedDay)), defaultValues: emptyCloseSigned })
  const { errors, isSubmitting, isDirty } = form.formState
  const [outcome, condition] = useWatch({ control: form.control, name: ['outcome', 'condition'] })
  const outcomeError = errors.outcome?.message
  // AC-46.9: once the induction is signed (also while the dialog is open, AC-49.3) it is no unmet condition. Judged by the signature,
  // not the status: a candidate from before the induction can be ready for activation without one (AC-49.10).
  const inductionSigned = c.induction !== null
  const { setValue } = form

  useEffect(() => {
    if (inductionSigned && condition === 'HsInduction') setValue('condition', '')
  }, [inductionSigned, condition, setValue])

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await closeCandidate(c.id, closeSignedBody(values))
      onClose()
    } catch (error) {
      if (error instanceof ApiFieldError && error.status === 409 && error.fieldErrors.status) onConflict(errorMessage(error))
      else showServerErrors(form, error, [...closeSignedFields])
    } finally {
      refresh()
    }
  })

  return (
    <FormDialog
      title="Close candidate"
      description={`Records what happened with ${c.fullName} and closes the record. This cannot be undone. It does not end a signed agreement.`}
      confirmLabel="Close candidate"
      busyLabel="Closing…"
      cancelLabel="Keep open"
      tone="danger"
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      <fieldset
        role="radiogroup"
        aria-labelledby="close-outcome-legend"
        aria-invalid={!!outcomeError}
        aria-describedby={outcomeError ? 'close-outcome-error close-outcome-hint' : 'close-outcome-hint'}
        className="flex flex-col gap-1.5"
      >
        <legend id="close-outcome-legend" className="mb-1.5 text-sm font-medium text-foreground">
          What happened?
        </legend>
        {Object.entries(outcomeLabels).map(([value, label]) => (
          <label key={value} className="flex min-h-7 cursor-pointer items-center gap-2.5 text-sm text-foreground">
            <input
              type="radio"
              value={value}
              className="size-[18px] flex-none accent-accent"
              {...form.register('outcome', {
                // Each outcome has its own note and messages.
                onChange: () => {
                  form.setValue('note', '')
                  form.clearErrors()
                },
              })}
            />
            {label}
          </label>
        ))}
        {outcomeError && (
          <p id="close-outcome-error" role="alert" className="text-xs text-danger">
            {outcomeError}
          </p>
        )}
      </fieldset>
      <p id="close-outcome-hint" className="text-[13px] text-muted-foreground">
        If none of these is true, do not close the candidate here.
      </p>
      <OutcomeFields form={form} signedDay={signedDay} outcome={outcome} condition={condition} inductionSigned={inductionSigned} />
      <p className="text-[13px] text-muted-foreground">
        Their link stops working, and they are not told by email: tell them yourself. The signed documents stay here, but the candidate can no
        longer open them. Send copies if they ask.
      </p>
    </FormDialog>
  )
}
