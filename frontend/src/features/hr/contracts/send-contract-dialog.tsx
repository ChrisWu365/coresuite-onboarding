import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { validIsoDate } from '@/features/hr/shared/iso-date'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { contractsKey, sendContract, type Contract } from './contracts-api'

const schema = z.object({ expiresOn: z.string().refine(...validIsoDate('Enter a valid date.')) })
type Values = z.infer<typeof schema>

type Props = Readonly<{ contract: Contract; onClose: () => void }>

/** Emails the contract to the employee; the sign-by date is optional. Closing is blocked while sending. */
export function SendContractDialog({ contract, onClose }: Props) {
  const queryClient = useQueryClient()
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { expiresOn: '' } })
  const { errors, isSubmitting, isDirty } = form.formState
  const requestClose = useUnsaved(isDirty)
  const refresh = () => queryClient.invalidateQueries({ queryKey: contractsKey(contract.employeeId) })

  const onSubmit = form.handleSubmit(async ({ expiresOn }) => {
    try {
      await sendContract(contract.id, expiresOn || undefined)
      await refresh()
      onClose()
    } catch (error) {
      showServerErrors(form, error, ['expiresOn'])
      // A 409 may mean the contract just expired or changed: the list behind the dialog shows the truth.
      void refresh()
    }
  })

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && requestClose(onClose)}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Send contract</DialogTitle>
          <DialogDescription>Email “{contract.title}” to the employee for signing. The sign-by date is optional.</DialogDescription>
        </DialogHeader>
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="contract-expires-on">Sign by (optional)</Label>
            <Input id="contract-expires-on" type="date" aria-invalid={!!errors.expiresOn} {...form.register('expiresOn')} />
            {errors.expiresOn && (
              <p role="alert" className="text-xs text-danger">
                {errors.expiresOn.message}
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
              {isSubmitting ? 'Sending…' : 'Send'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
