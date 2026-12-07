import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { saveBlob } from '@/features/hr/shared/save-blob'
import { downloadSignedPortalAgreement } from './portal-api'

const signedFileName = 'Employment agreement (signed).pdf'

/** AC-14.8 / AC-14.9: the download of the candidate's own sealed copy, and the notice when it could not be emailed. */
export function SignedAgreementDownload({ token, emailSent = true }: Readonly<{ token: string; emailSent?: boolean }>) {
  const [downloading, setDownloading] = useState(false)
  const [error, setError] = useState<string>()

  async function download() {
    setDownloading(true)
    setError(undefined)
    try {
      saveBlob(await downloadSignedPortalAgreement(token), signedFileName)
    } catch {
      setError('Could not download the signed agreement. Please try again.')
    } finally {
      setDownloading(false)
    }
  }

  return (
    <div className="flex flex-col gap-3">
      {!emailSent && (
        <p role="note" className="rounded-md border border-amber-200 bg-amber-50 p-3 text-sm text-amber-800">
          We could not email you a copy of the signed agreement. Please download it here and keep it.
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
      <div>
        <Button type="button" disabled={downloading} onClick={() => void download()}>
          {downloading ? 'Downloading…' : 'Download signed agreement'}
        </Button>
      </div>
    </div>
  )
}
