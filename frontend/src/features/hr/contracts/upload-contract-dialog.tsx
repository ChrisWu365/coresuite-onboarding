import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { validatePdf } from '@/features/hr/shared/document-upload-form'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { employeeDetailKey } from '@/api/query-keys'
import { contractsKey, uploadContract } from './contracts-api'

const schema = z.object({
  title: z.string().trim().min(1, 'Title is required.').max(200, 'Title must be 200 characters or fewer.'),
  file: z.custom<FileList>().superRefine((files, context) => {
    const problem = validatePdf(files?.[0])
    if (problem) context.addIssue({ code: 'custom', message: problem })
  }),
})
type Values = z.infer<typeof schema>

type Props = Readonly<{ employeeId: string; onClose: () => void }>

/** Uploads the contract PDF with a title; it is created ready to send. Closing is blocked while saving. */
export function UploadContractDialog({ employeeId, onClose }: Props) {
  const queryClient = useQueryClient()
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { title: '' } })
  const { errors, isSubmitting } = form.formState

  // The upload adds a contract and an employee document, so both the list and the detail page are stale.
  const refreshAfterUpload = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: contractsKey(employeeId) }),
      queryClient.invalidateQueries({ queryKey: employeeDetailKey(employeeId) }),
    ])

  const onSubmit = form.handleSubmit(async ({ title, file }) => {
    try {
      const pdf = file[0]
      if (!pdf) return
      await uploadContract(employeeId, title, pdf)
      await refreshAfterUpload()
      onClose()
    } catch (error) {
      showServerErrors(form, error, ['title', 'file'])
      // A 404 or 409 means the employee changed under us: show the current state behind the dialog.
      void refreshAfterUpload()
    }
  })

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Upload contract</DialogTitle>
          <DialogDescription>PDF only, up to 10 MB. The contract is created ready to send.</DialogDescription>
        </DialogHeader>
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="contract-title">Title</Label>
            <Input id="contract-title" aria-invalid={!!errors.title} {...form.register('title')} />
            {errors.title && (
              <p role="alert" className="text-xs text-rose-700">
                {errors.title.message}
              </p>
            )}
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="contract-file">PDF file</Label>
            <input id="contract-file" type="file" accept="application/pdf,.pdf" className="text-sm" {...form.register('file')} />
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
