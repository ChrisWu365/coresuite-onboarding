import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { Check } from 'lucide-react'
import { useForm, useWatch } from 'react-hook-form'
import { errorMessage } from '@/api/api-field-error'
import { FileInput } from '@/components/ui/file-input'
import { NativeSelect } from '@/components/ui/native-select'
import { workRightsOptions } from '@/features/hr/shared/onboarding-labels'
import { rightToWorkDocumentTypeId } from '@/features/hr/shared/document-types'
import { PortalApiError, saveRightToWork, uploadPortalDocument } from './portal-api'
import { proofFileProblem } from '@/features/hr/shared/proof-file'
import { rightToWorkFields, rightToWorkSchema, type RightToWorkValues } from './step-schemas'
import { Field, TextField } from '@/features/hr/shared/text-field'
import { runSave, StepShell, type StepProps } from './step-shell'

const isVisa = (status: string) => status === 'WorkVisa' || status === 'StudentVisa'

/** Step 2 (AC-10.9, AC-10.10): status, visa expiry for the two visas, and the required proof document. */
export function RightToWorkStep({ token, form: saved, onSaved, onBack, onBlocked }: StepProps) {
  const proof = saved.documents.find((document) => Number(document.documentTypeId) === rightToWorkDocumentTypeId)
  const [file, setFile] = useState<File>()
  const [proofError, setProofError] = useState<string>()
  const form = useForm<RightToWorkValues>({
    resolver: zodResolver(rightToWorkSchema),
    defaultValues: {
      status: saved.onboarding.workRightsStatus ?? ('' as RightToWorkValues['status']),
      visaExpiryDate: saved.onboarding.visaExpiryDate ?? '',
    },
  })
  const { errors, isSubmitting } = form.formState
  const status = useWatch({ control: form.control, name: 'status' })

  const onSubmit = form.handleSubmit(async (values) => {
    // A chosen file is always checked; without one, the proof already uploaded is enough.
    const problem = file ? proofFileProblem(file) : proof ? undefined : proofFileProblem(undefined)
    setProofError(problem)
    if (problem) return
    await runSave(form, [...rightToWorkFields], onBlocked, async () => {
      const saved = await saveRightToWork(token, { status: values.status, visaExpiryDate: isVisa(values.status) ? values.visaExpiryDate : null })
      if (file) {
        try {
          await uploadPortalDocument(token, rightToWorkDocumentTypeId, file)
        } catch (error) {
          // The status is saved already: the candidate only has to pick the file again.
          if (error instanceof PortalApiError && error.block) throw error
          setProofError(errorMessage(error))
          return
        }
      }
      await onSaved(saved.completedSteps)
    })
  })

  return (
    <StepShell title="Right to work in New Zealand" onSubmit={() => void onSubmit()} onBack={onBack} pending={isSubmitting} rootError={errors.root?.message}>
      <Field id="portal-status" label="Right to work status" error={errors.status?.message}>
        <NativeSelect
          id="portal-status"
          aria-invalid={!!errors.status}
          aria-describedby={errors.status ? 'portal-status-error' : undefined}
          {...form.register('status')}
        >
          <option value="">Choose…</option>
          {workRightsOptions.map((option) => (
            <option key={option.value} value={option.value}>
              {option.label}
            </option>
          ))}
        </NativeSelect>
      </Field>
      {isVisa(status) && (
        <TextField
          id="portal-visaExpiryDate"
          label="Visa expiry date"
          type="date"
          error={errors.visaExpiryDate?.message}
          registration={form.register('visaExpiryDate')}
        />
      )}
      <FileInput
        id="portal-proof"
        label="Proof of right to work"
        hint="A passport, NZ driver licence or visa grant letter. PDF, JPEG or PNG, up to 10 MB. On a phone you can take a photo."
        accept="application/pdf,image/jpeg,image/png,.pdf,.jpg,.jpeg,.png"
        error={proofError}
        onChange={(event) => setFile(event.target.files?.[0])}
      />
      {proof && !file && (
        <p className="flex items-start gap-2 text-[13px] font-medium text-success">
          <Check aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
          <span>
            Uploaded: <span className="break-all">{proof.originalFileName}</span>. Choose another file to replace it.
          </span>
        </p>
      )}
    </StepShell>
  )
}
