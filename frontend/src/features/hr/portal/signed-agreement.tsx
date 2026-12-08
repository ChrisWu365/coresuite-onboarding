import { downloadSignedPortalAgreement } from './portal-api'
import { DownloadButton } from './download-button'
import { downloadSignedAcknowledgement } from './portal-induction-api'

/** AC-14.8 / AC-14.9: the download of the candidate's own sealed copy, and the notice when it could not be emailed. */
export function SignedAgreementDownload({ token, emailSent = true }: Readonly<{ token: string; emailSent?: boolean }>) {
  return (
    <div className="flex flex-col gap-3">
      {!emailSent && (
        <p role="note" className="rounded-md border border-amber-200 bg-amber-50 p-3 text-sm text-amber-800">
          We could not email you a copy of the signed agreement. Please download it here and keep it.
        </p>
      )}
      <DownloadButton
        fetchBlob={() => downloadSignedPortalAgreement(token)}
        fileName="Employment agreement (signed).pdf"
        label="Download signed agreement"
        errorText="Could not download the signed agreement. Please try again."
      />
    </div>
  )
}

/** AC-16.13: the candidate's own signed H&S acknowledgement. */
export function SignedAcknowledgementDownload({ token }: Readonly<{ token: string }>) {
  return (
    <DownloadButton
      fetchBlob={() => downloadSignedAcknowledgement(token)}
      fileName="H&S acknowledgement (signed).pdf"
      label="Download signed H&S acknowledgement"
      errorText="Could not download the signed H&S acknowledgement. Please try again."
    />
  )
}
