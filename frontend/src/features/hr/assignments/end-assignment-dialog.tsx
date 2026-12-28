import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useMemo } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { validIsoDate } from '@/features/hr/shared/iso-date'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { endAssignment } from './assignments-api'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { refreshAssignments } from './assignment-form-support'

type Values = { endDate: string }

type Props = Readonly<{
  /** The employee page and the site page both have these three values for a row. */
  assignment: { id: string; employeeId: string; startDate: string }
  siteId: string
  onClose: () => void
}>

/** Ends an active assignment on a chosen last day (not before the start; a future day schedules the end). Closing is blocked while saving. */
export function EndAssignmentDialog({ assignment, siteId, onClose }: Props) {
  const queryClient = useQueryClient()
  // ISO dates compare correctly as text.
  const schema = useMemo(
    () =>
      z.object({
        endDate: z
          .string()
          .min(1, 'End date is required.')
          .refine(...validIsoDate())
          .refine((v) => v >= assignment.startDate, `End date cannot be before the start date (${formatDate(assignment.startDate)}).`),
      }),
    [assignment.startDate],
  )
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { endDate: '' } })
  const { errors, isSubmitting, isDirty } = form.formState
  const requestClose = useUnsaved(isDirty)

  const onSubmit = form.handleSubmit(async ({ endDate }) => {
    try {
      await endAssignment(assignment.employeeId, assignment.id, endDate)
      await refreshAssignments(queryClient, siteId)
      onClose()
    } catch (error) {
      showServerErrors(form, error, ['endDate'])
      void refreshAssignments(queryClient, siteId)
    }
  })

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && requestClose(onClose)}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>End assignment</DialogTitle>
          <DialogDescription>The end date is the last day of the assignment. A future date keeps it active until then.</DialogDescription>
        </DialogHeader>
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="end-date">End date</Label>
            <Input id="end-date" type="date" aria-invalid={!!errors.endDate} {...form.register('endDate')} />
            {errors.endDate && (
              <p role="alert" className="text-xs text-danger">
                {errors.endDate.message}
              </p>
            )}
          </div>
          {errors.root && (
            <p role="alert" className="text-sm text-danger">
              {errors.root.message}
            </p>
          )}
          <DialogFooter>
            <Button type="button" variant="secondary" disabled={isSubmitting} onClick={() => requestClose(onClose)}>
              Cancel
            </Button>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? 'Ending…' : 'End assignment'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
