import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { hsDocumentDetailKey, hsDocumentsQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { publishHsVersion } from './hs-documents-api'
import { HsQuizField, showHsServerErrors, useQuizDraft } from './hs-quiz-field'
import type { QuizQuestion } from './hs-quiz-rules'
import { validateHsFile } from './hs-source-file'

const schema = z.object({
  file: z.custom<FileList>().superRefine((files, context) => {
    const problem = validateHsFile(files?.[0])
    if (problem) context.addIssue({ code: 'custom', message: problem })
  }),
})
type Values = z.infer<typeof schema>

type Props = Readonly<{
  hsDocumentId: string
  nextVersion: number
  isMandatory: boolean
  /** The current version's quiz: the new version starts from a copy of it. */
  currentQuiz: readonly QuizQuestion[] | null
  onClose: () => void
}>

/** Publishes the next version of an H&S document. Closing is blocked while saving. */
export function PublishVersionDialog({ hsDocumentId, nextVersion, isMandatory, currentQuiz, onClose }: Props) {
  const queryClient = useQueryClient()
  const form = useForm<Values>({ resolver: zodResolver(schema) })
  const { errors, isSubmitting } = form.formState
  const quiz = useQuizDraft(currentQuiz)

  // The response is the list entry, not the detail: refetch both instead of patching the cache.
  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: hsDocumentDetailKey(hsDocumentId) }),
      queryClient.invalidateQueries({ queryKey: hsDocumentsQueryKey }),
    ])

  const onSubmit = form.handleSubmit(async ({ file }) => {
    try {
      const source = file[0]
      if (!source) return
      const payload = quiz.resolve(isMandatory)
      if (payload === undefined) return
      await publishHsVersion(hsDocumentId, source, payload)
      await refresh()
      onClose()
    } catch (error) {
      showHsServerErrors(form, error, ['file'], quiz.setError)
      // A 409 means the document changed under us (deactivated or published elsewhere): show it behind the dialog.
      void refresh()
    }
  })

  return (
    <Dialog open onOpenChange={(open) => !open && !isSubmitting && onClose()}>
      <DialogContent className="max-h-[90dvh] max-w-xl overflow-y-auto">
        <DialogHeader>
          <DialogTitle>Publish new version</DialogTitle>
          <DialogDescription>PDF or Word (.docx), up to 10 MB. This becomes version {nextVersion}; earlier versions stay downloadable.</DialogDescription>
        </DialogHeader>
        <form noValidate className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="hs-version-file">File (PDF or Word)</Label>
            <input id="hs-version-file" type="file" accept="application/pdf,.pdf,.docx" className="text-sm" {...form.register('file')} />
            {errors.file && <p role="alert" className="text-xs text-rose-700">{errors.file.message}</p>}
          </div>
          <HsQuizField required={isMandatory} draft={quiz} disabled={isSubmitting} />
          {errors.root && <p role="alert" className="text-sm text-rose-700">{errors.root.message}</p>}
          <DialogFooter>
            <Button type="button" variant="outline" disabled={isSubmitting} onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? 'Publishing…' : 'Publish'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
