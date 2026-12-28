import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { employeeDetailKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FileInput } from '@/components/ui/file-input'
import { validatePdf } from '@/features/hr/shared/document-upload-form'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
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
  const chosen = useWatch({ control: form.control, name: 'file' })
  const requestClose = useUnsaved(!!chosen?.length)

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
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && requestClose(onClose)}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Upload signed contract</DialogTitle>
          <DialogDescription>Upload the signed PDF of “{contract.title}”, up to 10 MB. The contract becomes Signed.</DialogDescription>
        </DialogHeader>
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <FileInput
            label="Signed PDF file"
            hint="PDF only, up to 10 MB"
            accept="application/pdf,.pdf"
            error={errors.file?.message}
            {...form.register('file')}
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
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? 'Uploading…' : 'Upload'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
