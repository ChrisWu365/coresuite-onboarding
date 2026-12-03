import { Check, Copy } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import type { CandidateLink } from './candidates-api'

type Props = Readonly<{
  link: Pick<CandidateLink, 'submissionUrl' | 'expiresAt' | 'emailSent'>
}>

/**
 * Shows a freshly issued submission link. The server returns the link exactly once (create and
 * regenerate), so the panel says so; reused by the regenerate-link action of the detail page.
 */
export function SubmissionLinkPanel({ link }: Props) {
  const [copyState, setCopyState] = useState<'idle' | 'copied' | 'failed'>('idle')

  async function copy() {
    try {
      await navigator.clipboard.writeText(link.submissionUrl)
      setCopyState('copied')
    } catch {
      setCopyState('failed')
    }
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-col gap-1.5">
        <Label htmlFor="submission-link">Submission link</Label>
        <div className="flex gap-2">
          <Input id="submission-link" readOnly value={link.submissionUrl} onFocus={(e) => e.target.select()} />
          <Button type="button" variant="outline" onClick={() => void copy()}>
            {copyState === 'copied' ? <Check className="size-4" /> : <Copy className="size-4" />}
            {copyState === 'copied' ? 'Copied' : 'Copy link'}
          </Button>
        </div>
        {copyState === 'failed' && (
          <p role="alert" className="text-xs text-rose-700">
            Could not copy automatically. Select the link and copy it manually.
          </p>
        )}
      </div>
      <p className="text-sm text-slate-600">Expires {formatDateTime(link.expiresAt)} (NZ time).</p>
      <p className="text-sm">
        {link.emailSent
          ? 'The link was sent to the candidate by email.'
          : 'No email was sent. Share the link with the candidate yourself.'}
      </p>
      <p role="note" className="rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-700">
        This link cannot be shown again. If it is lost, regenerate a new link (the old one stops working).
      </p>
    </div>
  )
}
