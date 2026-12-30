import type { ReactNode } from 'react'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { useReportUnsaved, useUnsavedForm } from '@/components/unsaved/use-unsaved'
import { some } from './bulk-counts'
import { BulkFrame } from './bulk-frame'
import { BulkPeople } from './bulk-people'
import { summary, type ActionTexts } from './bulk-texts'
import type { BulkFlow } from './use-bulk-flow'

/** What the bar gives each action's dialog. */
export type ActionProps = Readonly<{
  /** The selection as it was when the dialog opened: nobody else is reached. */
  ids: string[]
  /** The focus goes back to the bar's button, or to the list when that is gone. */
  onReturnFocus: () => void
  onClose: () => void
}>

type Props = Readonly<{
  title: string
  flow: BulkFlow
  texts: ActionTexts
  onReturnFocus: () => void
  onClose: () => void
  /** The form holds input that closing would discard. */
  changed?: boolean
  /** Submits the form; absent for an action without one, or while its choices cannot be offered. */
  onCheck?: () => void
  /** The fields of the form step. */
  children?: ReactNode
}>

export function BulkDialog({ title, flow, texts, onReturnFocus, onClose, changed = false, onCheck, children }: Props) {
  const { step } = flow
  const saving = step.name === 'saving'
  const form = useUnsavedForm()
  // While it saves, leaving is asked about too: with the dialog gone, nobody sees the result.
  useReportUnsaved(form, saving || (changed && step.name !== 'result'), saving ? 'saving' : 'discard')
  const close = () => form.requestClose(onClose)
  const { headline, text } = summary(step, texts)

  return (
    <BulkFrame
      title={title}
      step={step.name}
      locked={saving}
      onClose={close}
      onReturnFocus={onReturnFocus}
      footer={<Footer flow={flow} texts={texts} onClose={close} onDone={onClose} onCheck={onCheck} />}
    >
      {step.name === 'form' && step.refusal && (
        <Alert tone="danger" title={step.refusal}>
          Nothing was changed.
        </Alert>
      )}
      {/* Stays in the page when empty, so that what appears in it is announced. */}
      <div role="status" className="flex flex-col gap-1.5 empty:-mt-4">
        {headline && <strong className="text-foreground">{headline}</strong>}
        {text && <p className="text-body">{text}</p>}
      </div>
      {step.name === 'form' && children}
      {(step.name === 'review' || step.name === 'result') && (
        <BulkPeople result={step.result} texts={texts} done={step.name === 'result'} />
      )}
      {step.name === 'lost' && (
        <Alert tone="warning" title="We could not confirm the result">
          The connection was lost or the server had a problem, so it may have been saved. Check again: people who are
          already done are left out.
        </Alert>
      )}
      {step.name === 'failed' && (
        <Alert tone="danger" title="This did not work">
          Nothing was changed. Try again.
        </Alert>
      )}
    </BulkFrame>
  )
}

type FooterProps = Readonly<{
  flow: BulkFlow
  texts: ActionTexts
  onClose: () => void
  onDone: () => void
  onCheck: (() => void) | undefined
}>

function Footer({ flow, texts, onClose, onDone, onCheck }: FooterProps) {
  const { step } = flow
  if (step.name === 'result') return <Button onClick={onDone}>Done</Button>
  const busy = step.name === 'checking' || step.name === 'saving'
  const done = step.name === 'review' ? Number(step.result.doneCount) : 0
  return (
    <>
      {step.name === 'review' && onCheck && (
        <Button variant="ghost" onClick={flow.back}>
          Back
        </Button>
      )}
      <Button variant="secondary" disabled={busy} onClick={onClose}>
        {step.name === 'lost' ? 'Close' : 'Cancel'}
      </Button>
      {step.name === 'form' && onCheck && <Button onClick={onCheck}>Check</Button>}
      {done > 0 && <Button onClick={flow.run}>{`${texts.confirm} ${some(done)}`}</Button>}
      {step.name === 'lost' && <Button onClick={() => flow.check()}>Check again</Button>}
      {step.name === 'failed' && <Button onClick={() => flow.check()}>Try again</Button>}
    </>
  )
}
