import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm, useWatch } from 'react-hook-form'
import { hsDocumentDetailKey, hsDocumentsQueryKey, setupStatusKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { FileInput } from '@/components/ui/file-input'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { publishSchema, uploadSchema, type HsDocumentValues } from './hs-document-form-schema'
import { HsDocumentDetailsSection } from './hs-document-details-section'
import { publishHsVersion, uploadHsDocument } from './hs-documents-api'
import { HsQuizField, showHsServerErrors, useQuizDraft } from './hs-quiz-field'
import type { QuizQuestion } from './hs-quiz-rules'

type Props = Readonly<
  | { mode: 'upload'; onClose: () => void }
  | {
      mode: 'publish'
      hsDocumentId: string
      nextVersion: number
      isMandatory: boolean
      /** The current version's quiz: the new version starts from a copy of it. */
      currentQuiz: readonly QuizQuestion[] | null
      onClose: () => void
    }
>

/** Uploads version 1 of a new H&S document, or publishes the next version of one. Closing is blocked while saving. */
export function HsDocumentSheet(props: Props) {
  const { onClose } = props
  const publishing = props.mode === 'publish'
  const queryClient = useQueryClient()
  const form = useForm<HsDocumentValues>({
    resolver: zodResolver(publishing ? publishSchema : uploadSchema),
    defaultValues: { title: '', description: '', isMandatory: publishing ? props.isMandatory : true },
  })
  const { errors, isSubmitting, dirtyFields } = form.formState
  const quiz = useQuizDraft(publishing ? props.currentQuiz : undefined)
  const chosen = useWatch({ control: form.control, name: 'file' })
  // A file field stays "dirty" after the file is removed, so it is judged by what is chosen.
  const detailsChanged = Object.keys(dirtyFields).some((field) => field !== 'file')
  const requestClose = useUnsaved(detailsChanged || !!chosen?.length || quiz.changed)
  const watched = useWatch({ control: form.control, name: 'isMandatory' })
  const mandatory = publishing ? props.isMandatory : watched

  // The publish response is the list entry, not the detail: refetch both instead of patching the cache.
  const refresh = () =>
    Promise.all([
      publishing ? queryClient.invalidateQueries({ queryKey: hsDocumentDetailKey(props.hsDocumentId) }) : undefined,
      queryClient.invalidateQueries({ queryKey: hsDocumentsQueryKey }),
      queryClient.invalidateQueries({ queryKey: setupStatusKey }),
    ])

  const onSubmit = form.handleSubmit(async ({ title, description, isMandatory, file }) => {
    try {
      const source = file[0]
      if (!source) return
      const payload = quiz.resolve(mandatory)
      if (payload === undefined) return
      await (publishing
        ? publishHsVersion(props.hsDocumentId, source, payload)
        : uploadHsDocument({ title, description, isMandatory, file: source, quiz: payload }))
      await refresh()
      onClose()
    } catch (error) {
      showHsServerErrors(form, error, publishing ? ['file'] : ['title', 'description', 'isMandatory', 'file'], quiz.setError)
      // A 409 means the document changed under us (deactivated or published elsewhere): show it behind the sheet.
      if (publishing) void refresh()
    }
  })

  const copiedFrom = publishing ? props.nextVersion - 1 : 0
  const idleLabel = publishing ? 'Publish' : 'Upload'
  const busyLabel = publishing ? 'Publishing…' : 'Uploading…'
  return (
    <Sheet open onOpenChange={(open) => !open && !isSubmitting && requestClose(onClose)}>
      <SheetContent className="data-[side=right]:sm:max-w-[640px]">
        <SheetHeader>
          <SheetTitle>{publishing ? 'Publish new version' : 'Upload H&S document'}</SheetTitle>
          <SheetDescription>
            {publishing
              ? `PDF or Word (.docx), up to 10 MB. This becomes version ${props.nextVersion}; earlier versions stay downloadable.`
              : 'PDF or Word (.docx), up to 10 MB. This becomes version 1; a Word file is stored as a PDF.'}
          </SheetDescription>
        </SheetHeader>
        <form noValidate className="flex min-h-0 flex-1 flex-col" onSubmit={(event) => void onSubmit(event)}>
          <div className="flex flex-1 flex-col gap-5 overflow-y-auto px-4 pb-4">
            {!publishing && <HsDocumentDetailsSection form={form} />}
            <FileInput
              id={publishing ? 'hs-version-file' : 'hs-file'}
              label="File (PDF or Word)"
              hint="PDF or Word (.docx), up to 10 MB"
              accept="application/pdf,.pdf,.docx"
              error={errors.file?.message}
              {...form.register('file')}
            />
            {publishing && !!props.currentQuiz?.length && (
              <p className="text-xs text-muted-foreground">
                The quiz starts as a copy of version {copiedFrom}. Change it if the document changed.
              </p>
            )}
            <HsQuizField required={mandatory} draft={quiz} disabled={isSubmitting} />
            {errors.root && (
              <p role="alert" className="text-sm text-danger">
                {errors.root.message}
              </p>
            )}
            {isSubmitting && (
              <p role="status" className="text-sm text-muted-foreground">
                Saving… converting a Word file can take a few seconds.
              </p>
            )}
          </div>
          <SheetFooter className="flex-row justify-end border-t border-border">
            <Button type="button" variant="secondary" disabled={isSubmitting} onClick={() => requestClose(onClose)}>
              Cancel
            </Button>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? busyLabel : idleLabel}
            </Button>
          </SheetFooter>
        </form>
      </SheetContent>
    </Sheet>
  )
}
