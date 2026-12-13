import { useId, useRef, useState, type KeyboardEvent } from 'react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { PortalApiError, type PortalBlock } from './portal-api'
import { SignaturePad } from './signature-pad'

type Method = 'draw' | 'type'

export type SignatureValues = Readonly<{
  accepted: boolean
  drawnSignaturePng: string | null
  typedSignature: string | null
}>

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
  const ids = useId()
  const tabRefs = useRef<Record<Method, HTMLButtonElement | null>>({
    draw: null,
    type: null,
  })
  const panelId = `${ids}-panel`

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
        method === 'draw' ? { accepted, drawnSignaturePng: drawn, typedSignature: null } : { accepted, drawnSignaturePng: null, typedSignature: typedName },
      )
    } catch (caught) {
      if (caught instanceof PortalApiError && caught.block) onBlock(caught.block)
      else setError(errorMessage(caught))
      setPending(false)
    }
  }

  // WAI-ARIA tabs: one tab stop, arrow / Home / End move focus and select (automatic activation).
  function onTabKeyDown(event: KeyboardEvent<HTMLButtonElement>) {
    const next = {
      ArrowLeft: 'draw',
      ArrowRight: 'type',
      Home: 'draw',
      End: 'type',
    }[event.key] as Method | undefined
    if (!next) return
    event.preventDefault()
    choose(next)
    tabRefs.current[next]?.focus()
  }

  const tab = (value: Method, label: string) => (
    <button
      ref={(node) => {
        tabRefs.current[value] = node
      }}
      id={`${ids}-${value}`}
      type="button"
      role="tab"
      aria-selected={method === value}
      aria-controls={panelId}
      tabIndex={method === value ? 0 : -1}
      className={cn('h-10 rounded-control text-[15px] font-semibold', method === value ? 'bg-surface text-foreground shadow-xs' : 'bg-transparent text-body')}
      onClick={() => choose(value)}
      onKeyDown={onTabKeyDown}
    >
      {label}
    </button>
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
        <input
          type="checkbox"
          className="mt-0.5 size-[18px] shrink-0 accent-accent"
          checked={accepted}
          onChange={(event) => setAccepted(event.target.checked)}
        />
        <span>{acceptText}</span>
      </label>
      <div className="flex flex-col gap-3">
        <div role="tablist" aria-label="Signature method" className="grid grid-cols-2 gap-1 rounded-lg bg-divider p-1">
          {tab('draw', 'Draw')}
          {tab('type', 'Type')}
        </div>
        <div role="tabpanel" id={panelId} aria-labelledby={`${ids}-${method}`}>
          {method === 'draw' ? (
            <SignaturePad onChange={setDrawn} />
          ) : (
            <div className="flex flex-col gap-1.5">
              <Label htmlFor="typed-signature">Full legal name</Label>
              <Input id="typed-signature" value={typed} maxLength={200} autoComplete="off" onChange={(event) => setTyped(event.target.value)} />
              <p className="text-xs text-muted-foreground">
                It must match the legal name you entered in step 1 (capital letters and extra spaces do not matter).
              </p>
            </div>
          )}
        </div>
      </div>
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
      <Button type="submit" size="lg" className="w-full" disabled={!accepted || !hasSignature || pending}>
        {pending ? 'Signing…' : buttonLabel}
      </Button>
    </form>
  )
}
