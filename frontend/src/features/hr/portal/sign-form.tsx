import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { PortalApiError, signPortalAgreement, type PortalBlock, type SignBody, type SignResult } from './portal-api'
import { SignaturePad } from './signature-pad'

export const consentText =
  'I consent to receiving and signing this Individual Employment Agreement electronically under the Contract and Commercial Law Act 2017.'

type Method = 'draw' | 'type'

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
  const [consent, setConsent] = useState(false)
  const [method, setMethod] = useState<Method>('draw')
  const [drawn, setDrawn] = useState<string | null>(null)
  const [typed, setTyped] = useState('')
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string>()

  const typedName = typed.trim()
  const hasSignature = method === 'draw' ? drawn !== null : typedName !== ''

  function choose(next: Method) {
    // The pad is empty again when it comes back, so the stored drawing goes with it.
    setDrawn(null)
    setMethod(next)
  }

  async function sign() {
    const body: SignBody =
      method === 'draw'
        ? { consent, drawnSignaturePng: drawn, typedSignature: null }
        : { consent, drawnSignaturePng: null, typedSignature: typedName }
    setPending(true)
    setError(undefined)
    try {
      onSigned(await signPortalAgreement(token, body))
    } catch (caught) {
      if (caught instanceof PortalApiError && caught.block) onBlock(caught.block)
      else setError(signErrorMessage(caught))
      setPending(false)
    }
  }

  const tab = (value: Method, label: string) => (
    <Button type="button" role="tab" aria-selected={method === value} variant={method === value ? 'default' : 'outline'} onClick={() => choose(value)}>
      {label}
    </Button>
  )

  return (
    <form
      aria-label="Sign the agreement"
      className="flex flex-col gap-4"
      onSubmit={(event) => {
        event.preventDefault()
        if (consent && hasSignature && !pending) void sign()
      }}
    >
      <label className="flex items-start gap-3 text-sm">
        <input type="checkbox" className="mt-0.5 size-4 shrink-0" checked={consent} onChange={(event) => setConsent(event.target.checked)} />
        <span>{consentText}</span>
      </label>
      <div className="flex flex-col gap-3">
        <div role="tablist" aria-label="Signature method" className="flex gap-2">
          {tab('draw', 'Draw')}
          {tab('type', 'Type')}
        </div>
        {method === 'draw' ? (
          <SignaturePad onChange={setDrawn} />
        ) : (
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="typed-signature">Full legal name</Label>
            <Input id="typed-signature" value={typed} maxLength={200} autoComplete="off" onChange={(event) => setTyped(event.target.value)} />
            <p className="text-xs text-slate-500">It must match the legal name you entered in step 1 (capital letters and extra spaces do not matter).</p>
          </div>
        )}
      </div>
      {error && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
      <div>
        <Button type="submit" disabled={!consent || !hasSignature || pending}>
          {pending ? 'Signing…' : 'Sign Agreement'}
        </Button>
      </div>
    </form>
  )
}
