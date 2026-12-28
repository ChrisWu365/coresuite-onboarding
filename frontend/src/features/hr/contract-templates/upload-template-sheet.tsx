import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { contractTemplateDetailKey, contractTemplatesQueryKey, setupStatusKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { FileInput } from '@/components/ui/file-input'
import { Label } from '@/components/ui/label'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { SampleDownload } from '@/features/hr/shared/sample-download'
import { validateDocx } from '@/features/hr/shared/document-upload-form'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { ContractTemplatePreviewDialog } from './contract-template-preview-dialog'
import { createContractTemplate, previewContractTemplate, publishContractVersion } from './contract-templates-api'

const fileSchema = z.custom<FileList>().superRefine((files, context) => {
  const problem = validateDocx(files?.[0])
  if (problem) context.addIssue({ code: 'custom', message: problem })
})
const createSchema = z.object({
  title: z.string().trim().min(1, 'Title is required.').max(200, 'Title must be 200 characters or fewer.'),
  file: fileSchema,
})
// A new version has no title field: any value passes.
const versionSchema = createSchema.extend({ title: z.string() })
type Values = z.infer<typeof createSchema>

const fieldError = 'text-xs text-danger'

type Props = Readonly<{
  /** The template getting a new version; `undefined` creates a new template (version 1). */
  templateId?: string
  nextVersion?: number
  onClose: () => void
}>

/** Uploads a `.docx`: Preview merges it with sample data, Publish stores it. Closing is blocked while saving. */
export function UploadTemplateSheet({ templateId, nextVersion, onClose }: Props) {
  const queryClient = useQueryClient()
  const creating = templateId === undefined
  const form = useForm<Values>({
    // The title exists only when creating; a new version validates the file alone.
    resolver: zodResolver(creating ? createSchema : versionSchema),
    defaultValues: { title: '' },
  })
  const { errors, isSubmitting, dirtyFields } = form.formState
  const chosen = useWatch({ control: form.control, name: 'file' })
  // A file field stays "dirty" after the file is removed, so it is judged by what is chosen.
  const requestClose = useUnsaved(!!dirtyFields.title || !!chosen?.length)
  const [previewing, setPreviewing] = useState(false)
  const [previewUrl, setPreviewUrl] = useState<string>()
  // The URL is also kept in a ref so an unmount with the preview open still revokes it.
  const urlRef = useRef<string>(undefined)
  useEffect(
    () => () => {
      if (urlRef.current) URL.revokeObjectURL(urlRef.current)
    },
    [],
  )
  const busy = isSubmitting || previewing

  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: contractTemplatesQueryKey }),
      queryClient.invalidateQueries({ queryKey: setupStatusKey }),
      templateId ? queryClient.invalidateQueries({ queryKey: contractTemplateDetailKey(templateId) }) : undefined,
    ])

  const onPublish = form.handleSubmit(async ({ title, file }) => {
    try {
      const docx = file[0]
      if (!docx) return
      await (creating ? createContractTemplate(title, docx) : publishContractVersion(templateId, docx))
      await refresh()
      onClose()
    } catch (error) {
      showServerErrors(form, error, ['title', 'file'])
      // A 409 means the template changed under us (deactivated meanwhile): refresh what is behind the sheet.
      void refresh()
    }
  })

  function closePreview() {
    if (urlRef.current) URL.revokeObjectURL(urlRef.current)
    urlRef.current = undefined
    setPreviewUrl(undefined)
  }

  async function onPreview() {
    form.clearErrors()
    const docx = form.getValues('file')?.[0]
    const problem = validateDocx(docx)
    if (problem || !docx) {
      form.setError('file', { message: problem })
      return
    }
    setPreviewing(true)
    try {
      const url = URL.createObjectURL(await previewContractTemplate(docx))
      urlRef.current = url
      setPreviewUrl(url)
    } catch (error) {
      showServerErrors(form, error, ['file'])
    } finally {
      setPreviewing(false)
    }
  }

  return (
    <Sheet open onOpenChange={(open) => !open && !busy && requestClose(onClose)}>
      <SheetContent>
        <SheetHeader>
          <SheetTitle>{creating ? 'Upload template' : 'Upload new version'}</SheetTitle>
          <SheetDescription>
            A .docx file of up to 10 MB with merge tags such as {'{{legal_full_name}}'}.{' '}
            {creating ? 'This becomes version 1.' : `This becomes version ${nextVersion}.`}
          </SheetDescription>
        </SheetHeader>
        <form noValidate className="flex flex-1 flex-col gap-4 px-4" onSubmit={(event) => void onPublish(event)}>
          {creating && <SampleDownload kind="contract-template" />}
          {creating && (
            <div className="flex flex-col gap-1.5">
              <Label htmlFor="template-title">Title</Label>
              <Input id="template-title" aria-invalid={!!errors.title} {...form.register('title')} />
              {errors.title && <p role="alert" className={fieldError}>{errors.title.message}</p>}
            </div>
          )}
          <FileInput
            id="template-file"
            label="Word file (.docx)"
            hint=".docx, up to 10 MB"
            accept=".docx,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
            error={errors.file?.message}
            {...form.register('file')}
          />
          {errors.root && <p role="alert" className="text-sm text-danger">{errors.root.message}</p>}
          <SheetFooter className="px-0">
            <Button type="button" variant="secondary" disabled={busy} onClick={() => requestClose(onClose)}>
              Cancel
            </Button>
            <Button type="button" variant="secondary" disabled={busy} onClick={() => void onPreview()}>
              {previewing ? 'Previewing…' : 'Preview'}
            </Button>
            <Button type="submit" disabled={busy}>
              {isSubmitting ? 'Publishing…' : 'Publish'}
            </Button>
          </SheetFooter>
        </form>
        {previewUrl && <ContractTemplatePreviewDialog url={previewUrl} onClose={closePreview} />}
      </SheetContent>
    </Sheet>
  )
}
