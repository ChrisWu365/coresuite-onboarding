import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { dashboardQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { emailOutboxPrefix, retryAllFailedEmails, type RetryAllResult } from './email-outbox-api'

/** Confirms, then retries every failed job (the server skips older duplicates). Closing is blocked while running. */
export function RetryAllFailedDialog({ onClose }: Readonly<{ onClose: () => void }>) {
  const queryClient = useQueryClient()
  const [running, setRunning] = useState(false)
  const [error, setError] = useState<string>()
  const [result, setResult] = useState<RetryAllResult>()
  // The sidebar's failed-email count lives under the dashboard key.
  const refresh = () => Promise.all([queryClient.invalidateQueries({ queryKey: emailOutboxPrefix }), queryClient.invalidateQueries({ queryKey: dashboardQueryKey })])

  const run = async () => {
    setRunning(true)
    setError(undefined)
    try {
      setResult(await retryAllFailedEmails())
      await refresh()
    } catch (failure) {
      setError(errorMessage(failure))
      // A 409 changed nothing, but the list behind the dialog may be stale.
      if (failure instanceof ApiFieldError && failure.status === 409) void refresh()
    } finally {
      setRunning(false)
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && !running && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Retry all failed emails</DialogTitle>
          <DialogDescription>
            Puts every failed email back in the queue. If an employee has several failed emails, only the newest is retried.
          </DialogDescription>
        </DialogHeader>
        {result && (
          <p role="status" className="text-sm text-body">
            Retried {result.retriedCount} · {result.skippedCount} skipped
          </p>
        )}
        {error && (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        )}
        <DialogFooter>
          {result ? (
            <Button onClick={onClose}>Close</Button>
          ) : (
            <>
              <Button type="button" variant="secondary" disabled={running} onClick={onClose}>
                Cancel
              </Button>
              <Button type="button" disabled={running} onClick={() => void run()}>
                {running ? 'Retrying…' : 'Retry all failed'}
              </Button>
            </>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
