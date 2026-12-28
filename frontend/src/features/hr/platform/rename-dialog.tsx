import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Input } from '@/components/ui/input'
import { FormDialog } from '@/features/hr/shared/form-dialog'
import { Field } from '@/features/hr/shared/text-field'
import { showFailure, type DialogProps } from './dialog-props'
import { renameCompany } from './platform-api'

const schema = z.object({ name: z.string().trim().min(1, 'Enter the company name.').max(200, 'The name has at most 200 characters.') })
type Values = z.infer<typeof schema>

/** AC-34.27: an empty name, or one another company uses (ignoring case), comes back from the server under `name`. */
export function RenameDialog({ company, onClose, onDone, onStale }: DialogProps) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { name: company.name } })
  const { errors, isSubmitting, isDirty } = form.formState

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      onDone(await renameCompany(company.id, values.name, company.version))
    } catch (error) {
      showFailure(form, error, ['name'], onStale)
    }
  })

  return (
    <FormDialog
      title="Rename company"
      description="The new name shows in CoreSuite from the next page its members open."
      confirmLabel="Save"
      busyLabel="Saving…"
      rootError={errors.root?.message}
      submitting={isSubmitting}
      changed={isDirty}
      onClose={onClose}
      onSubmit={(event) => void onSubmit(event)}
    >
      <Field id="rename-name" label="Name" error={errors.name?.message}>
        <Input id="rename-name" maxLength={200} autoComplete="off" aria-invalid={!!errors.name} aria-describedby={errors.name ? 'rename-name-error' : undefined} {...form.register('name')} />
      </Field>
    </FormDialog>
  )
}
