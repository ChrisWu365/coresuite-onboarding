import type { UseFormReturn } from 'react-hook-form'
import { FormSection } from '@/components/ui/form-section'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { SampleDownload } from '@/features/hr/shared/sample-download'
import { TextField } from '@/features/hr/shared/text-field'
import type { HsDocumentValues } from './hs-document-form-schema'

type Props = Readonly<{ form: UseFormReturn<HsDocumentValues> }>

const fieldError = 'text-xs text-danger'

/** The "Document" section of the upload sheet: sample download, title, description (optional) and the mandatory flag. */
export function HsDocumentDetailsSection({ form }: Props) {
  const { register, formState: { errors } } = form
  return (
    <FormSection title="Document">
      <SampleDownload kind="hs-document" />
      <TextField id="hs-title" label="Title" error={errors.title?.message} registration={register('title')} />
      <div className="flex flex-col gap-1.5">
        <Label htmlFor="hs-description">Description (optional)</Label>
        <Textarea id="hs-description" rows={2} aria-invalid={!!errors.description} {...register('description')} />
        {errors.description && (
          <p role="alert" className={fieldError}>
            {errors.description.message}
          </p>
        )}
      </div>
      <div className="flex flex-col gap-1.5">
        <div className="flex items-center gap-2">
          <input id="hs-mandatory" type="checkbox" className="size-4 accent-accent" {...register('isMandatory')} />
          <Label htmlFor="hs-mandatory">Mandatory: employees must acknowledge it</Label>
        </div>
        {errors.isMandatory && (
          <p role="alert" className={fieldError}>
            {errors.isMandatory.message}
          </p>
        )}
      </div>
    </FormSection>
  )
}
