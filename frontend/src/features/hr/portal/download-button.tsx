import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { saveBlob } from '@/features/hr/shared/save-blob'

/** A portal download button (full width, secondary) with its own pending state and error line. */
export function DownloadButton({
  fetchBlob,
  fileName,
  label,
  errorText,
}: Readonly<{ fetchBlob: () => Promise<Blob>; fileName: string; label: string; errorText: string }>) {
  const [downloading, setDownloading] = useState(false)
  const [error, setError] = useState<string>()

  async function download() {
    setDownloading(true)
    setError(undefined)
    try {
      saveBlob(await fetchBlob(), fileName)
    } catch {
      setError(errorText)
    } finally {
      setDownloading(false)
    }
  }

  return (
    <div className="flex flex-col gap-2">
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
      <Button type="button" size="lg" variant="secondary" className="w-full" disabled={downloading} onClick={() => void download()}>
        {downloading ? 'Downloading…' : label}
      </Button>
    </div>
  )
}
