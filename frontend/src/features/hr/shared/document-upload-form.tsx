import { useRef, useState, type SubmitEvent } from 'react'
import { Button } from '@/components/ui/button'
import { FileInput } from '@/components/ui/file-input'
import { Label } from '@/components/ui/label'
import { NativeSelect } from '@/components/ui/native-select'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { rightToWorkDocumentTypeId, type DocumentTypeOption } from './document-types'
import { proofFileProblem } from './proof-file'
import { useCandidateAction } from './use-candidate-action'

const maxDocumentBytes = 10 * 1024 * 1024

/** Client-side mirror of the server rules (PDF, at most 10 MB); the server re-checks the content. */
export function validatePdf(file: File | undefined): string | undefined {
  if (!file) return 'Choose a PDF file.'
  if (!file.name.toLowerCase().endsWith('.pdf')) return 'Only PDF files are accepted.'
  if (file.size > maxDocumentBytes) return 'The file must be 10 MB or smaller.'
  return undefined
}

/** Same rules for a Word template (.docx, at most 10 MB). */
export function validateDocx(file: File | undefined): string | undefined {
  if (!file) return 'Choose a .docx file.'
  if (!file.name.toLowerCase().endsWith('.docx')) return 'Only .docx files are accepted.'
  if (file.size > maxDocumentBytes) return 'The file must be 10 MB or smaller.'
  return undefined
}

/** The right-to-work proof also accepts JPEG and PNG (a phone photo); every other type is PDF only. */
const proofAccept = 'application/pdf,image/jpeg,image/png,.pdf,.jpg,.jpeg,.png'

type Props = Readonly<{
  /** The types offered in the select (the admin sees all seven, the candidate four). */
  types: readonly DocumentTypeOption[]
  upload: (documentTypeId: number, file: File) => Promise<unknown>
  /** What happens when a type already has a document. */
  note?: string
  /** Queries refreshed after the upload (candidates by default). */
  queryKey?: readonly unknown[]
  /**
   * Whether the member may upload (AC-31.21). Without it only the messages show: after a refused upload `me` is read again
   * and the form is no longer offered, but the refusal and the last result stay on screen.
   */
  permitted?: boolean
  /** AC-48.18: the admin pages ask before a chosen file is left behind; the portal never does (AC-48.14). */
  askOnLeave?: boolean
}>

export function DocumentUploadForm({
  types,
  upload,
  note = 'Uploading a type that already has a document replaces it.',
  queryKey,
  permitted = true,
  askOnLeave = false,
}: Props) {
  const { run, pending, error, clearError } = useCandidateAction(queryKey)
  const fileInput = useRef<HTMLInputElement>(null)
  const [typeId, setTypeId] = useState<number>(types[0]?.id ?? 0)
  const [fileError, setFileError] = useState<string>()
  const [uploaded, setUploaded] = useState<string>()
  // Remounting the file field after an upload clears the chosen file it shows.
  const [fileKey, setFileKey] = useState(0)
  const [chosen, setChosen] = useState(false)
  useUnsaved(askOnLeave && permitted && chosen)
  const isProof = typeId === rightToWorkDocumentTypeId

  async function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    const file = fileInput.current?.files?.[0]
    setUploaded(undefined)
    clearError()
    const problem = isProof ? (file ? proofFileProblem(file) : 'Choose a PDF, JPEG or PNG file.') : validatePdf(file)
    setFileError(problem)
    if (problem || !file) return
    if ((await run(() => upload(typeId, file))) !== undefined) {
      setUploaded(file.name)
      setFileKey((key) => key + 1)
      setChosen(false)
    }
  }

  const messages = (
    <>
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
      {uploaded && (
        <p role="status" className="text-sm text-success">
          Uploaded {uploaded}.
        </p>
      )}
    </>
  )
  if (!permitted) return error || uploaded ? <div className="flex flex-col gap-3">{messages}</div> : null

  return (
    <form noValidate onSubmit={(event) => void submit(event)} className="flex flex-col gap-3 border-t border-divider pt-4">
      <h3 className="text-sm font-medium text-foreground">Upload a document</h3>
      <p className="text-xs text-muted-foreground">
        {isProof ? 'PDF, JPEG or PNG' : 'PDF only'}, up to 10 MB. {note}
      </p>
      <div className="flex flex-col gap-3">
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="document-type">Document type</Label>
          <NativeSelect id="document-type" value={typeId} onChange={(event) => setTypeId(Number(event.target.value))}>
            {types.map((type) => (
              <option key={type.id} value={type.id}>
                {type.label}
              </option>
            ))}
          </NativeSelect>
        </div>
        <FileInput
          key={fileKey}
          id="document-file"
          ref={fileInput}
          label={isProof ? 'File' : 'PDF file'}
          hint={isProof ? 'PDF, JPEG or PNG, up to 10 MB' : 'PDF, up to 10 MB'}
          accept={isProof ? proofAccept : 'application/pdf,.pdf'}
          error={fileError}
          onChange={(event) => setChosen(!!event.target.files?.length)}
        />
        <div>
          <Button type="submit" disabled={pending}>
            {pending ? 'Uploading…' : 'Upload'}
          </Button>
        </div>
      </div>
      {messages}
    </form>
  )
}
