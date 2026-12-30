import { zodResolver } from '@hookform/resolvers/zod'
import { useQuery } from '@tanstack/react-query'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { siteAssignmentsKey } from '@/api/query-keys'
import { listSites, siteListKey } from '@/api/sites-list-api'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { NativeSelect } from '@/components/ui/native-select'
import { assignmentShape, LabelledField, RoleAndStartFields } from '@/features/hr/shared/assignment-fields'
import { nzToday } from '@/features/hr/shared/nz-today'
import { bulkAssignSite } from './bulk-actions-api'
import { some } from './bulk-counts'
import { BulkDialog, type ActionProps } from './bulk-dialog'
import type { ActionTexts } from './bulk-texts'
import { useBulkFlow } from './use-bulk-flow'

const schema = z.object({
  siteId: z.string().min(1, 'Choose a site.'),
  ...assignmentShape,
})
type Values = z.infer<typeof schema>

export function SiteDialog({ ids, onReturnFocus, onClose }: ActionProps) {
  const sites = useQuery({ queryKey: siteListKey(false), queryFn: () => listSites(false) })
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { siteId: '', roleAtSite: '', startDate: nzToday() },
  })
  const { errors, isDirty } = form.formState
  const siteId = useWatch({ control: form.control, name: 'siteId' })
  const name = sites.data?.find((site) => site.id === siteId)?.name ?? 'the site'
  const flow = useBulkFlow(
    { name: 'form' },
    {
      missing: 'The site was not found.',
      onRefused: () => void sites.refetch(),
      alsoChanges: [siteAssignmentsKey(siteId)],
    },
  )
  const texts: ActionTexts = {
    confirm: 'Assign',
    will: `will be assigned to ${name}`,
    did: `assigned to ${name}`,
    emails: () => 'Nobody is emailed.',
    alreadyAssigned: 'Already at this site',
  }
  const submit = form.handleSubmit((values) => {
    // A site that went away is no longer offered, though the form still holds its id.
    if (!sites.data?.some((site) => site.id === values.siteId)) {
      form.setError('siteId', { message: 'Choose a site.' })
      return
    }
    const body = { employeeIds: ids, siteId: values.siteId, roleAtSite: values.roleAtSite.trim() || null, startDate: values.startDate }
    flow.check((validateOnly) => bulkAssignSite({ ...body, validateOnly }))
  })
  const offered = sites.data !== undefined && sites.data.length > 0

  return (
    <BulkDialog
      title="Assign to a site"
      flow={flow}
      texts={texts}
      onReturnFocus={onReturnFocus}
      onClose={onClose}
      changed={isDirty}
      onCheck={offered ? () => void submit() : undefined}
    >
      <p className="text-body">For {some(ids.length)}. Nothing is saved before you have seen the check.</p>
      {sites.isPending && <Loading compact>Loading sites…</Loading>}
      {sites.isError && <LoadError variant="inline" message="Could not load the sites." onRetry={() => void sites.refetch()} />}
      {sites.data?.length === 0 && <p className="text-muted-foreground">No active sites. Create or reactivate a site first.</p>}
      {offered && (
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void submit(event)}>
          <LabelledField label="Site" id="bulk-site" error={errors.siteId?.message}>
            <NativeSelect id="bulk-site" aria-invalid={!!errors.siteId} {...form.register('siteId')}>
              <option value="">Choose a site</option>
              {sites.data.map((site) => (
                <option key={site.id} value={site.id}>
                  {site.name}
                </option>
              ))}
            </NativeSelect>
          </LabelledField>
          <RoleAndStartFields
            idPrefix="bulk"
            role={form.register('roleAtSite')}
            start={form.register('startDate')}
            roleError={errors.roleAtSite?.message}
            startError={errors.startDate?.message}
          />
        </form>
      )}
    </BulkDialog>
  )
}
