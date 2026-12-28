import { Download } from 'lucide-react'
import { useState } from 'react'
import { failureMessage } from '@/api/api-field-error'
import { downloadSample, type SampleKind } from '@/api/sample-documents-api'
import { Button } from '@/components/ui/button'
import { saveBlob } from './save-blob'

const skeleton = 'The sample shows the structure only. Replace it with your own reviewed wording before you upload.'
const samples = {
  'contract-template': { label: 'Download sample template', fileName: 'contract-template-sample.docx', note: skeleton },
  'hs-document': { label: 'Download sample document', fileName: 'hs-document-sample.docx', note: skeleton },
  'employee-import': { label: 'Download template', fileName: 'employee-import-template.xlsx', note: 'The second sheet explains each column.' },
} as const

/** Downloads a starter file; the note says what to do with it (a `.docx` is a skeleton to replace before upload). */
export function SampleDownload({ kind }: Readonly<{ kind: SampleKind }>) {
  const { label, fileName, note } = samples[kind]
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string>()

  async function download() {
    setBusy(true)
    setError(undefined)
    try {
      saveBlob(await downloadSample(kind), fileName)
    } catch (failure) {
      setError(failureMessage(failure, `Could not download ${fileName}. Please try again.`))
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="flex flex-col items-start gap-1">
      <Button type="button" variant="secondary" size="sm" disabled={busy} onClick={() => void download()}>
        <Download className="size-4" />
        {busy ? 'Downloading…' : label}
      </Button>
      <p className="text-xs text-muted-foreground">{note}</p>
      {error && <p role="alert" className="text-xs text-danger">{error}</p>}
    </div>
  )
}
