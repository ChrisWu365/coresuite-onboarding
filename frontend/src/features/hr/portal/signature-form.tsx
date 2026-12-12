import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { PortalApiError, type PortalBlock } from './portal-api'
import { SignaturePad } from './signature-pad'

type Method = 'draw' | 'type'

export type SignatureValues = Readonly<{ accepted: boolean; drawnSignaturePng: string | null; typedSignature: string | null }>

/**
 * AC-14.1 / AC-14.2 / AC-16.6: a ticked statement, a drawn or typed signature and a submit button. The agreement
 * (consent) and the H&S declaration share it; `submit` makes the call, `errorMessage` words a refusal.
 */
export function SignatureForm({
  ariaLabel,
  acceptText,
  buttonLabel,
  submit,
  errorMessage,
  onBlock,
}: Readonly<{
  ariaLabel: string
  acceptText: string
  buttonLabel: string
  submit: (values: SignatureValues) => Promise<void>
  errorMessage: (error: unknown) => string
  onBlock: (block: PortalBlock) => void
}>) {
  const [accepted, setAccepted] = useState(false)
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
    setPending(true)
    setError(undefined)
    try {
      await submit(
        method === 'draw'
          ? { accepted, drawnSignaturePng: drawn, typedSignature: null }
          : { accepted, drawnSignaturePng: null, typedSignature: typedName },
      )
    } catch (caught) {
      if (caught instanceof PortalApiError && caught.block) onBlock(caught.block)
      else setError(errorMessage(caught))
      setPending(false)
    }
  }

  const tab = (value: Method, label: string) => (
    <Button type="button" role="tab" aria-selected={method === value} variant={method === value ? 'primary' : 'secondary'} onClick={() => choose(value)}>
      {label}
    </Button>
  )

  return (
    <form
      aria-label={ariaLabel}
      className="flex flex-col gap-4"
      onSubmit={(event) => {
        event.preventDefault()
        if (accepted && hasSignature && !pending) void sign()
      }}
    >
      <label className="flex items-start gap-3 text-sm">
        <input type="checkbox" className="mt-0.5 size-4 shrink-0" checked={accepted} onChange={(event) => setAccepted(event.target.checked)} />
        <span>{acceptText}</span>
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
        <Button type="submit" disabled={!accepted || !hasSignature || pending}>
          {pending ? 'Signing…' : buttonLabel}
        </Button>
      </div>
    </form>
  )
}
