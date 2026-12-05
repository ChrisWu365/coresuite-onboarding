import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { employeeDetailKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { validatePdf } from '@/features/hr/shared/document-upload-form'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { contractsKey, uploadSignedContract, type Contract } from './contracts-api'

const schema = z.object({
  file: z.custom<FileList>().superRefine((files, context) => {
    const problem = validatePdf(files?.[0])
    if (problem) context.addIssue({ code: 'custom', message: problem })
  }),
})
type Values = z.infer<typeof schema>

type Props = Readonly<{ contract: Contract; onClose: () => void }>

/** Uploads the signed PDF of a sent contract and marks it signed. Closing is blocked while saving. */
export function SignContractDialog({ contract, onClose }: Props) {
  const queryClient = useQueryClient()
  const form = useForm<Values>({ resolver: zodResolver(schema) })
  const { errors, isSubmitting } = form.formState

  // The signed PDF is also an employee document, so the list and the detail page are both stale.
  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: contractsKey(contract.employeeId) }),
      queryClient.invalidateQueries({ queryKey: employeeDetailKey(contract.employeeId) }),
    ])

  const onSubmit = form.handleSubmit(async ({ file }) => {
    try {
      const pdf = file[0]
      if (!pdf) return
      await uploadSignedContract(contract.id, pdf)
      await refresh()
      onClose()
    } catch (error) {
      showServerErrors(form, error, ['file'])
      // A 409 may mean the contract just expired or was cancelled: the list behind the dialog shows the truth.
      void refresh()
    }
  })

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Upload signed contract</DialogTitle>
          <DialogDescription>Upload the signed PDF of “{contract.title}”, up to 10 MB. The contract becomes Signed.</DialogDescription>
        </DialogHeader>
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="signed-contract-file">Signed PDF file</Label>
            <input id="signed-contract-file" type="file" accept="application/pdf,.pdf" className="text-sm" {...form.register('file')} />
            {errors.file && (
              <p role="alert" className="text-xs text-rose-700">
                {errors.file.message}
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
              {isSubmitting ? 'Uploading…' : 'Upload'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
