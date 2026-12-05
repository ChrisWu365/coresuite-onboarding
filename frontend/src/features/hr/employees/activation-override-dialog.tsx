import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { activateEmployee } from './employees-api'

/** Mirrors the server: 1 to 500 characters once trimmed, not blank (`Employee.IsValidOverrideReason`). */
const schema = z.object({
  overrideReason: z
    .string()
    .refine((v) => v.trim().length > 0, 'Enter a reason to activate anyway.')
    .refine((v) => v.trim().length <= 500, 'The reason can be at most 500 characters.'),
})
type Values = z.infer<typeof schema>

type Props = Readonly<{ employeeId: string; missingItems: string[]; onDone: () => void; onClose: () => void }>

/** Lists what is unmet and activates anyway with a reason (kept in the employee's history). */
export function ActivationOverrideDialog({ employeeId, missingItems, onDone, onClose }: Props) {
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { overrideReason: '' } })
  const { errors, isSubmitting } = form.formState

  const onSubmit = form.handleSubmit(async ({ overrideReason }) => {
    try {
      await activateEmployee(employeeId, overrideReason)
      onDone()
    } catch (error) {
      showServerErrors(form, error, ['overrideReason'])
    }
  })

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Employee is not ready to activate</DialogTitle>
          <DialogDescription>These items are still unmet. Give a reason to activate anyway.</DialogDescription>
        </DialogHeader>
        <ul aria-label="Unmet items" className="list-disc pl-5 text-sm">
          {missingItems.map((item) => (
            <li key={item}>{item}</li>
          ))}
        </ul>
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="override-reason">Override reason</Label>
            <Textarea id="override-reason" aria-invalid={!!errors.overrideReason} {...form.register('overrideReason')} />
            {errors.overrideReason && (
              <p role="alert" className="text-xs text-rose-700">
                {errors.overrideReason.message}
              </p>
            )}
          </div>
          {errors.root && (
            <p role="alert" className="text-sm text-rose-700">
              {errors.root.message}
            </p>
          )}
          <DialogFooter>
            <Button type="button" variant="outline" disabled={isSubmitting} onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? 'Activating…' : 'Activate with override'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
