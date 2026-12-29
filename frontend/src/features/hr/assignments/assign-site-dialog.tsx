import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { assignmentShape, RoleAndStartFields } from '@/features/hr/shared/assignment-fields'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { assignSite } from './assignments-api'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { refreshAssignments } from './assignment-form-support'
import { ChoiceSelect, choicesUnavailable, type Choices } from './choice-select'

const schema = z.object({
  employeeId: z.string().min(1, 'Choose an employee.'),
  siteId: z.string().min(1, 'Choose a site.'),
  ...assignmentShape,
})
type Values = z.infer<typeof schema>
const serverFields: (keyof Values)[] = ['siteId', 'roleAtSite', 'startDate']

type Props = Readonly<{
  /** The employee page fixes the employee and passes the active sites as `choices`. */
  employeeId?: string
  /** The site page fixes the site and passes the employees as `choices`. */
  siteId?: string
  /** Options for the one select the form shows (the side that is not fixed). */
  choices: Choices
  onClose: () => void
}>

/** Assigns an employee to a site. Mounted only while open; closing is blocked while saving. */
export function AssignSiteDialog({ employeeId, siteId, choices, onClose }: Props) {
  const queryClient = useQueryClient()
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { employeeId: employeeId ?? '', siteId: siteId ?? '', roleAtSite: '', startDate: '' },
  })
  const { errors, isSubmitting, isDirty } = form.formState
  const requestClose = useUnsaved(isDirty)

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await assignSite(values.employeeId, {
        siteId: values.siteId,
        roleAtSite: values.roleAtSite.trim() || null,
        startDate: values.startDate,
      })
      await refreshAssignments(queryClient, values.siteId)
      onClose()
    } catch (error) {
      showServerErrors(form, error, serverFields)
      // After a 409 the page must show the state the server actually has.
      void refreshAssignments(queryClient, values.siteId)
    }
  })

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && requestClose(onClose)}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Assign to a site</DialogTitle>
          <DialogDescription>An employee can have one active assignment per site.</DialogDescription>
        </DialogHeader>
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          {!employeeId && (
            <ChoiceSelect
              id="assign-employee"
              label="Employee"
              placeholder="Choose an employee"
              noun="employees"
              emptyMessage="No employees yet."
              choices={choices}
              error={errors.employeeId?.message}
              selectProps={form.register('employeeId')}
            />
          )}
          {!siteId && (
            <ChoiceSelect
              id="assign-site"
              label="Site"
              placeholder="Choose a site"
              noun="sites"
              emptyMessage="No active sites. Create or reactivate a site first."
              choices={choices}
              error={errors.siteId?.message}
              selectProps={form.register('siteId')}
            />
          )}
          <RoleAndStartFields
            idPrefix="assign"
            role={form.register('roleAtSite')}
            start={form.register('startDate')}
            roleError={errors.roleAtSite?.message}
            startError={errors.startDate?.message}
          />
          {errors.root && (
            <p role="alert" className="text-sm text-danger">
              {errors.root.message}
            </p>
          )}
          <DialogFooter>
            <Button type="button" variant="secondary" disabled={isSubmitting} onClick={() => requestClose(onClose)}>
              Cancel
            </Button>
            <Button type="submit" disabled={isSubmitting || choicesUnavailable(choices)}>
              {isSubmitting ? 'Assigning…' : 'Assign'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
