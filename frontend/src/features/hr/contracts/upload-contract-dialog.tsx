import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { FileInput } from '@/components/ui/file-input'
import { validatePdf } from '@/features/hr/shared/document-upload-form'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { employeeDetailKey } from '@/api/query-keys'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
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
  const { errors, isSubmitting, dirtyFields } = form.formState
  const chosen = useWatch({ control: form.control, name: 'file' })
  // A file field stays "dirty" after the file is removed, so it is judged by what is chosen.
  const requestClose = useUnsaved(!!dirtyFields.title || !!chosen?.length)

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
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && requestClose(onClose)}>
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
              <p role="alert" className="text-xs text-danger">
                {errors.title.message}
              </p>
            )}
          </div>
          <FileInput label="PDF file" hint="PDF only, up to 10 MB" accept="application/pdf,.pdf" error={errors.file?.message} {...form.register('file')} />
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
