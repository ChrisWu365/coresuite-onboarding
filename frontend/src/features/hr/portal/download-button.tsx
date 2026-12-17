import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { PortalApiError, type PortalBlock } from './portal-api'
import { saveBlob } from '@/features/hr/shared/save-blob'

/** A portal download button (full width, secondary) with its own pending state and error line. */
export function DownloadButton({
  fetchBlob,
  fileName,
  label,
  errorText,
  onBlock,
}: Readonly<{ fetchBlob: () => Promise<Blob>; fileName: string; label: string; errorText: string; onBlock: (block: PortalBlock) => void }>) {
  const [downloading, setDownloading] = useState(false)
  const [error, setError] = useState<string>()

  async function download() {
    setDownloading(true)
    setError(undefined)
    try {
      saveBlob(await fetchBlob(), fileName)
    } catch (caught) {
      // AC-37.7: the company lost access meanwhile, so the page changes instead of showing a download error.
      if (caught instanceof PortalApiError && caught.block === 'unavailable') onBlock(caught.block)
      else setError(errorText)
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
