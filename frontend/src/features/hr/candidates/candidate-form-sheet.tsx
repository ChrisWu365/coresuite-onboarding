import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm, type UseFormRegisterReturn } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { CandidateApiError } from '@/api/candidate-api-error'
import { candidatesQueryKey } from '@/api/query-keys'
import { createCandidate, type CandidateLink } from './candidates-api'
import { SubmissionLinkPanel } from './submission-link-panel'

// Mirrors the server rules for instant feedback; the server stays the authority and its 400 answers
// are mapped onto the fields below.
const schema = z.object({
  fullName: z.string().trim().min(1, 'Preferred name is required.').max(100, 'Preferred name must be 100 characters or fewer.'),
  email: z
    .string()
    .trim()
    .min(1, 'Email is required.')
    .max(320, 'Email must be 320 characters or fewer.')
    .refine((value) => !value || z.email().safeParse(value).success, 'Enter a valid email address.'),
  mobilePhone: z.string().trim().max(50, 'Mobile phone must be 50 characters or fewer.'),
  positionTitle: z.string().trim().min(1, 'Job role is required.').max(200, 'Job role must be 200 characters or fewer.'),
  // NZD per hour: above 0, at most 1000 and at most two decimals (the server's rule).
  payRate: z
    .string()
    .trim()
    .min(1, 'Pay rate is required.')
    .regex(/^\d+(\.\d{1,2})?$/, 'Enter the pay rate as a number with at most 2 decimals.')
    .refine((value) => Number(value) > 0, 'Pay rate must be greater than 0.')
    .refine((value) => Number(value) <= 1000, 'Pay rate must be 1000 or less.'),
  sendEmail: z.boolean(),
})
type FormValues = z.infer<typeof schema>
const textFields = ['fullName', 'email', 'mobilePhone', 'positionTitle', 'payRate'] as const

type Props = Readonly<{ open: boolean; onClose: () => void }>

export function CandidateFormSheet({ open, onClose }: Props) {
  // The link is shown inside the sheet that created it, so it never leaves this component.
  const [created, setCreated] = useState<CandidateLink>()
  const [pending, setPending] = useState(false)

  const close = () => {
    if (pending) return
    setCreated(undefined)
    onClose()
  }

  return (
    <Sheet open={open} onOpenChange={(next) => !next && close()}>
      <SheetContent>
        <SheetHeader>
          <SheetTitle>{created ? 'Candidate created' : 'New candidate'}</SheetTitle>
          <SheetDescription>
            {created
              ? 'Give the candidate this link so they can fill in their details and upload documents.'
              : 'Add a candidate and issue the link they use to submit their details.'}
          </SheetDescription>
        </SheetHeader>
        {created ? (
          <>
            <div className="px-4">
              <SubmissionLinkPanel link={created} />
            </div>
            <SheetFooter>
              <Button type="button" onClick={close}>
                Done
              </Button>
            </SheetFooter>
          </>
        ) : (
          <CandidateForm onCreated={setCreated} onPending={setPending} onCancel={close} />
        )}
      </SheetContent>
    </Sheet>
  )
}

type FormProps = Readonly<{
  onCreated: (link: CandidateLink) => void
  onPending: (pending: boolean) => void
  onCancel: () => void
}>

function CandidateForm({ onCreated, onPending, onCancel }: FormProps) {
  const queryClient = useQueryClient()
  const form = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { fullName: '', email: '', mobilePhone: '', positionTitle: '', payRate: '', sendEmail: false },
  })
  const { errors, isSubmitting } = form.formState

  const onSubmit = form.handleSubmit(async (values) => {
    onPending(true)
    try {
      const { mobilePhone, payRate, ...rest } = values
      const link = await createCandidate({ ...rest, payRate: Number(payRate), mobilePhone: mobilePhone || undefined })
      void queryClient.invalidateQueries({ queryKey: candidatesQueryKey })
      onCreated(link)
    } catch (error) {
      const fieldErrors = error instanceof CandidateApiError ? error.fieldErrors : {}
      const rejected = textFields.filter((field) => fieldErrors[field]?.[0])
      for (const field of rejected) {
        form.setError(field, { message: fieldErrors[field]![0] })
      }
      if (rejected.length === 0) {
        form.setError('root', { message: 'Could not create the candidate. Please try again.' })
      }
    } finally {
      onPending(false)
    }
  })

  return (
    <form onSubmit={(event) => void onSubmit(event)} noValidate className="flex flex-1 flex-col">
      <div className="flex flex-col gap-4 px-4">
        <TextField id="candidate-full-name" label="Preferred name" error={errors.fullName?.message} maxLength={100} registration={form.register('fullName')} />
        <TextField id="candidate-email" label="Email" type="email" error={errors.email?.message} maxLength={320} registration={form.register('email')} />
        <TextField id="candidate-mobile" label="Mobile phone (optional)" type="tel" error={errors.mobilePhone?.message} maxLength={50} registration={form.register('mobilePhone')} />
        <TextField id="candidate-position" label="Job role" error={errors.positionTitle?.message} maxLength={200} registration={form.register('positionTitle')} />
        <TextField id="candidate-pay-rate" label="Pay rate (NZD per hour)" inputMode="decimal" error={errors.payRate?.message} maxLength={8} registration={form.register('payRate')} />
        <div className="flex items-center gap-2">
          <input
            id="candidate-send-email"
            type="checkbox"
            className="size-4 accent-slate-900"
            {...form.register('sendEmail')}
          />
          <Label htmlFor="candidate-send-email">Send the link by email</Label>
        </div>
        {errors.root && (
          <p role="alert" className="text-sm text-rose-700">
            {errors.root.message}
          </p>
        )}
        {isSubmitting && (
          <p role="status" className="text-sm text-slate-600">
            Creating the candidate… sending the email can take a few seconds.
          </p>
        )}
      </div>
      <SheetFooter>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Creating…' : 'Create candidate'}
        </Button>
        <Button type="button" variant="outline" disabled={isSubmitting} onClick={onCancel}>
          Cancel
        </Button>
      </SheetFooter>
    </form>
  )
}

type TextFieldProps = Readonly<{
  id: string
  label: string
  type?: string
  inputMode?: 'decimal'
  maxLength: number
  error: string | undefined
  registration: UseFormRegisterReturn
}>

function TextField({ id, label, type, inputMode, maxLength, error, registration }: TextFieldProps) {
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      <Input
        id={id}
        type={type}
        inputMode={inputMode}
        maxLength={maxLength}
        aria-invalid={!!error}
        aria-describedby={error ? `${id}-error` : undefined}
        {...registration}
      />
      {error && (
        <p id={`${id}-error`} role="alert" className="text-xs text-rose-700">
          {error}
        </p>
      )}
    </div>
  )
}
