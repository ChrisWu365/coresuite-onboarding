import { useState } from 'react'
import { failureMessage } from '@/api/api-field-error'
import { downloadDocument } from '@/api/documents-api'
import { saveBlob } from './save-blob'

type Downloadable = Readonly<{ id: string; originalFileName: string }>

/** Downloads a document through the authenticated API and saves it; tracks the running download and its error. */
export function useDocumentDownload() {
  const [downloading, setDownloading] = useState<string>()
  const [error, setError] = useState<string>()

  async function download(document: Downloadable) {
    setDownloading(document.id)
    setError(undefined)
    try {
      saveBlob(await downloadDocument(document.id), document.originalFileName)
    } catch (failure) {
      setError(failureMessage(failure, `Could not download ${document.originalFileName}. Please try again.`))
    } finally {
      setDownloading(undefined)
    }
  }

  return { downloading, error, download }
}
