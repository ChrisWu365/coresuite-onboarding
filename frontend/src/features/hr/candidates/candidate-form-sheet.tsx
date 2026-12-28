import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Button } from '@/components/ui/button'
import { FormSection } from '@/components/ui/form-section'
import { Label } from '@/components/ui/label'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { failureMessage } from '@/api/api-field-error'
import { CandidateApiError } from '@/api/candidate-api-error'
import { candidatesQueryKey, setupStatusKey } from '@/api/query-keys'
import { TextField } from '@/features/hr/shared/text-field'
import { useDetailAccess } from '@/features/hr/shared/use-detail-access'
import { useReportUnsaved, useUnsavedForm } from '@/components/unsaved/use-unsaved'
import { candidateSchema, candidateSchemaWithoutPay, candidateTextFields, type CandidateFormValues } from './candidate-form-schema'
import { ContractTemplateSelect, NoContractTemplate } from './contract-template-select'
import { createCandidate, type CandidateLink } from './candidates-api'
import { HsWarning } from './hs-warning'
import { SubmissionLinkPanel } from './submission-link-panel'

type Props = Readonly<{ open: boolean; onClose: () => void }>

function description(created: CandidateLink | undefined) {
  if (!created) return 'Add a candidate and issue the link they use to submit their details.'
  if (created.submissionUrl === null) return 'The candidate was added.'
  return 'Give the candidate this link so they can fill in their details and upload documents.'
}

export function CandidateFormSheet({ open, onClose }: Props) {
  // The link is shown inside the sheet that created it, so it never leaves this component.
  const [created, setCreated] = useState<CandidateLink>()
  const [pending, setPending] = useState(false)

  const form = useUnsavedForm()

  const close = () => {
    if (pending) return
    form.requestClose(() => {
      setCreated(undefined)
      onClose()
    })
  }

  return (
    <Sheet open={open} onOpenChange={(next) => !next && close()}>
      <SheetContent className="overflow-y-auto data-[side=right]:sm:max-w-[480px]">
        <SheetHeader>
          <SheetTitle>{created ? 'Candidate created' : 'New candidate'}</SheetTitle>
          <SheetDescription>
            {description(created)}
          </SheetDescription>
        </SheetHeader>
        {created ? (
          <>
            <div className="px-4">
              <SubmissionLinkPanel link={created} to={created.candidate.email} created />
            </div>
            <SheetFooter>
              <Button type="button" onClick={close}>
                Done
              </Button>
            </SheetFooter>
          </>
        ) : (
          <CandidateForm guard={form} onCreated={setCreated} onPending={setPending} onCancel={close} />
        )}
      </SheetContent>
    </Sheet>
  )
}

type FormProps = Readonly<{
  guard: Readonly<{ id: symbol }>
  onCreated: (link: CandidateLink) => void
  onPending: (pending: boolean) => void
  onCancel: () => void
}>

function CandidateForm({ guard, onCreated, onPending, onCancel }: FormProps) {
  const queryClient = useQueryClient()
  // AC-31.20: without `pay.read` the pay rate is not offered and null is sent. AC-31.23: the link opens everything the candidate entered, so only a caller
  // with all three permissions chooses whether to email it; for anyone else the server always does.
  const { pay: canSetPay, all: choosesEmail } = useDetailAccess()
  const form = useForm<CandidateFormValues>({
    resolver: zodResolver(canSetPay ? candidateSchema : candidateSchemaWithoutPay),
    defaultValues: { fullName: '', email: '', mobilePhone: '', positionTitle: '', payRate: '', startDate: '', contractTemplateId: '', requireReviewBeforeContract: false, sendEmail: true },
  })
  const { errors, isSubmitting, isDirty } = form.formState
  useReportUnsaved(guard, isDirty)

  const onSubmit = form.handleSubmit(async (values) => {
    onPending(true)
    try {
      const { mobilePhone, payRate, contractTemplateId, ...rest } = values
      const link = await createCandidate({
        ...rest,
        payRate: canSetPay ? Number(payRate) : null,
        sendEmail: choosesEmail ? rest.sendEmail : true,
        mobilePhone: mobilePhone || undefined,
        contractTemplateId: contractTemplateId || undefined,
      })
      void queryClient.invalidateQueries({ queryKey: candidatesQueryKey })
      void queryClient.invalidateQueries({ queryKey: setupStatusKey })
      onCreated(link)
    } catch (error) {
      const fieldErrors = error instanceof CandidateApiError ? error.fieldErrors : {}
      const rejected = candidateTextFields.filter((field) => fieldErrors[field]?.[0])
      for (const field of rejected) {
        form.setError(field, { message: fieldErrors[field]![0] })
      }
      // The picker is not rendered when no template is active, so a template refusal is shown on the form.
      if (fieldErrors.contractTemplateId?.[0]) form.setError('root', { message: fieldErrors.contractTemplateId[0] })
      else if (rejected.length === 0) form.setError('root', { message: failureMessage(error, 'Could not create the candidate. Please try again.') })
    } finally {
      onPending(false)
    }
  })

  return (
    <form onSubmit={(event) => void onSubmit(event)} noValidate className="flex flex-1 flex-col">
      <div className="flex flex-col gap-5 px-4">
        <NoContractTemplate />
        <HsWarning />
        <FormSection title="Candidate">
          <TextField id="candidate-full-name" label="Preferred name" error={errors.fullName?.message} maxLength={100} registration={form.register('fullName')} />
          <TextField id="candidate-email" label="Email" type="email" error={errors.email?.message} maxLength={320} registration={form.register('email')} />
          <TextField id="candidate-mobile" label="Mobile phone (optional)" type="tel" error={errors.mobilePhone?.message} maxLength={50} registration={form.register('mobilePhone')} />
        </FormSection>
        <FormSection title="Offer">
          <TextField id="candidate-position" label="Job role" error={errors.positionTitle?.message} maxLength={200} registration={form.register('positionTitle')} />
          <div className="grid gap-3 sm:grid-cols-2">
            {canSetPay && (
              <TextField id="candidate-pay-rate" label="Pay rate (NZD per hour)" inputMode="decimal" error={errors.payRate?.message} maxLength={8} registration={form.register('payRate')} />
            )}
            <TextField id="candidate-start-date" label="Start date" type="date" error={errors.startDate?.message} maxLength={10} registration={form.register('startDate')} />
          </div>
          <ContractTemplateSelect id="candidate-template" registration={form.register('contractTemplateId')} />
        </FormSection>
        <div className="flex items-center gap-2">
          <input id="candidate-review" type="checkbox" className="size-4 accent-accent" {...form.register('requireReviewBeforeContract')} />
          <Label htmlFor="candidate-review">Review the details before the agreement is generated</Label>
        </div>
        {choosesEmail && (
          <div className="flex items-center gap-2">
            <input id="candidate-send-email" type="checkbox" className="size-4 accent-accent" {...form.register('sendEmail')} />
            <Label htmlFor="candidate-send-email">Send the link by email</Label>
          </div>
        )}
        {errors.root && (
          <p role="alert" className="text-sm text-danger">
            {errors.root.message}
          </p>
        )}
        {isSubmitting && (
          <p role="status" className="text-sm text-muted-foreground">
            Creating the candidate… sending the email can take a few seconds.
          </p>
        )}
      </div>
      <SheetFooter>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Creating…' : 'Create candidate'}
        </Button>
        <Button type="button" variant="secondary" disabled={isSubmitting} onClick={onCancel}>
          Cancel
        </Button>
      </SheetFooter>
    </form>
  )
}
