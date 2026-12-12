import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Field } from '@/features/hr/shared/text-field'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { payRateProblem } from './candidate-form-schema'
import type { ApproveBody, ApproveResult, CandidateDetail } from './candidates-api'
import { SubmissionLinkPanel } from './submission-link-panel'

type Props = Readonly<{
  candidate: Pick<CandidateDetail, 'payRate' | 'startDate'>
  result: ApproveResult | undefined
  pending: boolean
  error: string | undefined
  onConfirm: (body: ApproveBody) => void
  onClose: () => void
}>

/**
 * Approve & Generate Contract (AC-13.12). The pay rate starts at the current rate; the start date is asked only for a
 * candidate from before the agreement flow that has none. The new link is shown once, inside this dialog.
 */
export function ApproveDialog({ candidate, result, pending, error, onConfirm, onClose }: Props) {
  const needsStartDate = !candidate.startDate
  const [payRate, setPayRate] = useState(candidate.payRate == null ? '' : String(Number(candidate.payRate)))
  const [startDate, setStartDate] = useState('')
  const [problem, setProblem] = useState<{ payRate?: string; startDate?: string }>({})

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
    <Dialog open onOpenChange={(open) => !open && !pending && onClose()}>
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
            <SubmissionLinkPanel link={result} />
            <DialogFooter>
              <Button type="button" onClick={onClose}>
                Done
              </Button>
            </DialogFooter>
          </>
        ) : (
          <>
            <Field id="approve-pay-rate" label="Pay rate (NZD per hour)" error={problem.payRate}>
              <Input
                id="approve-pay-rate"
                inputMode="decimal"
                maxLength={8}
                value={payRate}
                aria-invalid={!!problem.payRate}
                onChange={(event) => setPayRate(event.target.value)}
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
              <Button type="button" variant="secondary" disabled={pending} onClick={onClose}>
                Cancel
              </Button>
              <Button type="button" disabled={pending} onClick={submit}>
                {pending ? 'Generating…' : 'Approve & Generate Contract'}
              </Button>
            </DialogFooter>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}
