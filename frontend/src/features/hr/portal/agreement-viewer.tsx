import { useCallback } from 'react'
import { downloadPortalAgreement, type PortalBlock } from './portal-api'
import { PdfViewer } from './pdf-viewer'

/** AC-14.1: the unsigned agreement in the page; the draft download stays next to it. */
export function AgreementViewer({
  token,
  onBlock,
  onLoaded,
}: Readonly<{ token: string; onBlock: (block: PortalBlock) => void; onLoaded?: (blob: Blob) => void }>) {
  const load = useCallback(() => downloadPortalAgreement(token), [token])
  return <PdfViewer load={load} label="Agreement" noun="agreement" hint="Download the draft below" onBlock={onBlock} onLoaded={onLoaded} />
}
