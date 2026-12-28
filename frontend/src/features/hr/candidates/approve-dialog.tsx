import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Field } from '@/features/hr/shared/text-field'
import { useShown } from '@/features/hr/shared/use-shown'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { payRateProblem } from './candidate-form-schema'
import { showCandidatePayRate } from './candidate-show-api'
import type { ApproveBody, ApproveResult, CandidateDetail } from './candidates-api'
import { SubmissionLinkPanel } from './submission-link-panel'

type Props = Readonly<{
  candidate: Pick<CandidateDetail, 'id' | 'startDate'>
  result: ApproveResult | undefined
  pending: boolean
  error: string | undefined
  onConfirm: (body: ApproveBody) => void
  onClose: () => void
}>

/**
 * Approve & Generate Contract (AC-13.12). Opening it loads the current pay rate from the server (purpose Approve, logged, AC-41.4);
 * Approve stays off until it is loaded, and a failure offers Retry, so a missing rate is never sent. The start date is asked only for a
 * candidate from before the agreement flow that has none. The new link is shown once, inside this dialog.
 */
export function ApproveDialog({ candidate, result, pending, error, onConfirm, onClose }: Props) {
  const needsStartDate = !candidate.startDate
  const loaded = useShown(() => showCandidatePayRate(candidate.id, 'Approve'), { onOpen: true })
  const [typed, setTyped] = useState<string>()
  // The field starts at the loaded rate; once the user types, their text wins.
  const payRate = typed ?? (loaded.values == null ? '' : String(loaded.values))
  const [startDate, setStartDate] = useState('')
  const [problem, setProblem] = useState<{ payRate?: string; startDate?: string }>({})

  // Once the result shows there is nothing left to lose (AC-48.16).
  const changed = !result && ((typed !== undefined && typed !== String(loaded.values ?? '')) || startDate !== '')
  const requestClose = useUnsaved(changed)

  function submit() {
    const next = {
      payRate: payRateProblem(payRate),
      startDate: needsStartDate && !isIsoDate(startDate) ? 'Enter the start date.' : undefined,
    }
    setProblem(next)
    if (next.payRate || next.startDate) return
    onConfirm({ payRate: Number(payRate), ...(needsStartDate && { startDate }) })
  }

  return (
    <Dialog open onOpenChange={(open) => !open && !pending && requestClose(onClose)}>
      <DialogContent className="max-w-lg">
        <DialogHeader>
          <DialogTitle>{result ? 'Agreement generated' : 'Approve & Generate Contract'}</DialogTitle>
          <DialogDescription>
            {result
              ? 'The candidate continues at step 2 with this new link. The previous link no longer works.'
              : 'Generates the agreement from the locked template and asks the candidate to continue.'}
          </DialogDescription>
        </DialogHeader>
        {result ? (
          <>
            <SubmissionLinkPanel link={result} to={result.candidate.email} />
            <DialogFooter>
              <Button type="button" onClick={onClose}>
                Done
              </Button>
            </DialogFooter>
          </>
        ) : (
          <>
            {loaded.status === 'loading' && (
              <p role="status" className="text-sm text-muted-foreground">
                Loading the pay rate…
              </p>
            )}
            {loaded.status === 'failed' && (
              <div role="alert" className="flex flex-wrap items-center gap-2 text-sm text-danger">
                The pay rate could not be loaded.
                <Button type="button" variant="secondary" size="sm" onClick={loaded.load}>
                  Retry
                </Button>
              </div>
            )}
            <Field id="approve-pay-rate" label="Pay rate (NZD per hour)" error={problem.payRate}>
              <Input
                id="approve-pay-rate"
                inputMode="decimal"
                maxLength={8}
                disabled={loaded.status !== 'shown'}
                value={payRate}
                aria-invalid={!!problem.payRate}
                onChange={(event) => setTyped(event.target.value)}
              />
            </Field>
            {needsStartDate && (
              <Field id="approve-start-date" label="Start date" error={problem.startDate}>
                <Input
                  id="approve-start-date"
                  type="date"
                  value={startDate}
                  aria-invalid={!!problem.startDate}
                  onChange={(event) => setStartDate(event.target.value)}
                />
              </Field>
            )}
            {error && (
              <p role="alert" className="text-sm text-danger">
                {error}
              </p>
            )}
            {pending && (
              <p role="status" className="text-sm text-muted-foreground">
                Generating the agreement… this can take a few seconds.
              </p>
            )}
            <DialogFooter>
              <Button type="button" variant="secondary" disabled={pending} onClick={() => requestClose(onClose)}>
                Cancel
              </Button>
              <Button type="button" disabled={pending || loaded.status !== 'shown'} onClick={submit}>
                {pending ? 'Generating…' : 'Approve & Generate Contract'}
              </Button>
            </DialogFooter>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}
