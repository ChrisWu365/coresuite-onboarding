import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useNavigate } from '@tanstack/react-router'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { NativeSelect } from '@/components/ui/native-select'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { Field } from '@/features/hr/shared/text-field'
import { useBypassUnsaved, useUnsaved } from '@/components/unsaved/use-unsaved'
import { companiesKey, companyKey, createCompany } from './platform-api'

// Mirrors the server (name 1 to 200 characters, trimmed). A day before today needs New Zealand's clock, so the server decides it.
const schema = z.object({
  name: z.string().trim().min(1, 'Enter the company name.').max(200, 'The name has at most 200 characters.'),
  status: z.enum(['Trial', 'Active']),
  expiresOn: z.string().refine((value) => !value || isIsoDate(value), 'Enter a valid date.'),
})
type Values = z.infer<typeof schema>

/** AC-34.5, AC-34.6: name, starting status and an optional last day. It cannot close while saving; the new company's page opens when it is done. */
export function NewCompanySheet({ onClose }: Readonly<{ onClose: () => void }>) {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { name: '', status: 'Trial', expiresOn: '' } })
  const { errors, isSubmitting, isDirty } = form.formState
  const requestClose = useUnsaved(isDirty)
  const bypass = useBypassUnsaved()

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      const created = await createCompany(values.name, values.status, values.expiresOn || null)
      queryClient.setQueryData(companyKey(created.id), created)
      void queryClient.invalidateQueries({ queryKey: companiesKey })
      await bypass(() => navigate({ to: '/platform/$tenantId', params: { tenantId: created.id }, search: { created: true } }))
    } catch (error) {
      showServerErrors(form, error, ['name', 'expiresOn'])
    }
  })

  return (
    <Sheet open onOpenChange={(open) => !open && !isSubmitting && requestClose(onClose)}>
      <SheetContent showCloseButton={!isSubmitting}>
        <SheetHeader>
          <SheetTitle>New company</SheetTitle>
          <SheetDescription>It starts with the standard roles and email templates and no members. Invite its owner next.</SheetDescription>
        </SheetHeader>
        <form noValidate className="flex flex-1 flex-col" onSubmit={(event) => void onSubmit(event)}>
          <div className="flex flex-col gap-4 px-4">
            {errors.root && <Alert tone="danger" title={errors.root.message} />}
            <Field id="company-name" label="Name" error={errors.name?.message}>
              <Input id="company-name" maxLength={200} autoComplete="off" aria-invalid={!!errors.name} aria-describedby={errors.name ? 'company-name-error' : undefined} {...form.register('name')} />
            </Field>
            <Field id="company-status" label="Status">
              <NativeSelect id="company-status" {...form.register('status')}>
                <option value="Trial">Trial</option>
                <option value="Active">Active</option>
              </NativeSelect>
            </Field>
            <Field id="company-last-day" label="Last day with access (optional)" hint="New Zealand time. Leave empty for no end date." error={errors.expiresOn?.message}>
              <Input id="company-last-day" type="date" aria-invalid={!!errors.expiresOn} aria-describedby={errors.expiresOn ? 'company-last-day-error' : undefined} {...form.register('expiresOn')} />
            </Field>
            {isSubmitting && <p role="status" className="text-[13px] text-body">Creating the company…</p>}
          </div>
          <SheetFooter>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? 'Creating…' : 'Create company'}
            </Button>
            <Button type="button" variant="secondary" disabled={isSubmitting} onClick={() => requestClose(onClose)}>
              Cancel
            </Button>
          </SheetFooter>
        </form>
      </SheetContent>
    </Sheet>
  )
}
