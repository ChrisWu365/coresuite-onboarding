import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { hsDocumentsQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { FileInput } from '@/components/ui/file-input'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { SampleDownload } from '@/features/hr/shared/sample-download'
import { uploadHsDocument } from './hs-documents-api'
import { HsQuizField, showHsServerErrors, useQuizDraft } from './hs-quiz-field'
import { validateHsFile } from './hs-source-file'

const schema = z.object({
  title: z.string().trim().min(1, 'Title is required.').max(200, 'Title must be 200 characters or fewer.'),
  description: z.string().trim().max(2000, 'Description must be 2000 characters or fewer.'),
  isMandatory: z.boolean(),
  file: z.custom<FileList>().superRefine((files, context) => {
    const problem = validateHsFile(files?.[0])
    if (problem) context.addIssue({ code: 'custom', message: problem })
  }),
})
type Values = z.infer<typeof schema>

const fieldError = 'text-xs text-danger'

/** Uploads version 1 of a new H&S document. Closing is blocked while saving. */
export function UploadHsDocumentDialog({ onClose }: Readonly<{ onClose: () => void }>) {
  const queryClient = useQueryClient()
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: { title: '', description: '', isMandatory: true } })
  const { errors, isSubmitting } = form.formState
  const quiz = useQuizDraft()
  const isMandatory = useWatch({ control: form.control, name: 'isMandatory' })

  const onSubmit = form.handleSubmit(async ({ title, description, isMandatory, file }) => {
    try {
      const source = file[0]
      if (!source) return
      const payload = quiz.resolve(isMandatory)
      if (payload === undefined) return
      await uploadHsDocument({ title, description, isMandatory, file: source, quiz: payload })
      await queryClient.invalidateQueries({ queryKey: hsDocumentsQueryKey })
      onClose()
    } catch (error) {
      showHsServerErrors(form, error, ['title', 'description', 'isMandatory', 'file'], quiz.setError)
    }
  })

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && onClose()}>
      <DialogContent className="max-h-[90dvh] max-w-xl overflow-y-auto">
        <DialogHeader>
          <DialogTitle>Upload H&amp;S document</DialogTitle>
          <DialogDescription>PDF or Word (.docx), up to 10 MB. This becomes version 1; a Word file is stored as a PDF.</DialogDescription>
        </DialogHeader>
        <SampleDownload kind="hs-document" />
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="hs-title">Title</Label>
            <Input id="hs-title" aria-invalid={!!errors.title} {...form.register('title')} />
            {errors.title && <p role="alert" className={fieldError}>{errors.title.message}</p>}
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="hs-description">Description (optional)</Label>
            <Textarea id="hs-description" aria-invalid={!!errors.description} {...form.register('description')} />
            {errors.description && <p role="alert" className={fieldError}>{errors.description.message}</p>}
          </div>
          <div className="flex flex-col gap-1.5">
            <div className="flex items-center gap-2">
              <input id="hs-mandatory" type="checkbox" className="accent-accent" {...form.register('isMandatory')} />
              <Label htmlFor="hs-mandatory">Mandatory: employees must acknowledge it</Label>
            </div>
            {errors.isMandatory && <p role="alert" className={fieldError}>{errors.isMandatory.message}</p>}
          </div>
          <FileInput
            id="hs-file"
            label="File (PDF or Word)"
            hint="PDF or Word (.docx), up to 10 MB"
            accept="application/pdf,.pdf,.docx"
            error={errors.file?.message}
            {...form.register('file')}
          />
          <HsQuizField required={isMandatory} draft={quiz} disabled={isSubmitting} />
          {errors.root && <p role="alert" className="text-sm text-danger">{errors.root.message}</p>}
          <DialogFooter>
            <Button type="button" variant="secondary" disabled={isSubmitting} onClick={onClose}>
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
