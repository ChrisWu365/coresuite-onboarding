import { PortalApiError, signPortalAgreement, type PortalBlock, type SignResult } from './portal-api'
import { SignatureForm } from './signature-form'

export const consentText =
  'I consent to receiving and signing this Individual Employment Agreement electronically under the Contract and Commercial Law Act 2017.'

/** AC-14.5 / AC-14.6: what the candidate reads when the server refuses the signature. */
export function signErrorMessage(error: unknown): string {
  if (error instanceof PortalApiError) {
    if (error.status === 403 && error.reason === 'no_agreement') {
      return 'Your agreement can no longer be signed here. It may already be signed: reload this page to see where it stands.'
    }
    if (error.status === 400 || error.status === 429) {
      const messages = Object.values(error.fieldErrors).flat()
      if (messages.length > 0) return messages.join(' ')
    }
  }
  return 'We could not sign your agreement and nothing was saved. Please try again.'
}

/** AC-14.1 / AC-14.2: consent, a drawn or typed signature, and "Sign Agreement". */
export function SignForm({ token, onSigned, onBlock }: Readonly<{ token: string; onSigned: (result: SignResult) => void; onBlock: (block: PortalBlock) => void }>) {
  return (
    <SignatureForm
      ariaLabel="Sign the agreement"
      acceptText={consentText}
      buttonLabel="Sign Agreement"
      errorMessage={signErrorMessage}
      onBlock={onBlock}
      submit={async ({ accepted, drawnSignaturePng, typedSignature }) => {
        onSigned(await signPortalAgreement(token, { consent: accepted, drawnSignaturePng, typedSignature }))
      }}
    />
  )
}
