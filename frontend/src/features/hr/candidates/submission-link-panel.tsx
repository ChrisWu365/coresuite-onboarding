import { Check, Copy } from 'lucide-react'
import { useState } from 'react'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import type { CandidateLink } from './candidates-api'

type Props = Readonly<{
  link: Pick<CandidateLink, 'submissionUrl' | 'expiresAt' | 'emailSent'>
  /** A new candidate has no earlier link, so the failed-email message does not mention one. */
  created?: boolean
}>

/**
 * AC-31.23: without all three permissions the server returns no link, because it opens everything the candidate entered.
 * The candidate still got it by email, or sending failed and a colleague with full access must make a new link.
 */
function LinkNotShown({ emailSent, created }: Readonly<{ emailSent: boolean; created: boolean }>) {
  if (emailSent) {
    return (
      <Alert tone="info" title={created ? 'Link sent' : 'New link sent'}>
        The link went to the candidate by email. It is not shown here because it opens details you do not have access to.
      </Alert>
    )
  }
  return (
    <Alert tone="danger" title="The link could not be sent">
      {created ? 'The email to the candidate failed.' : 'The email to the candidate failed, and the old link no longer works.'} Ask a colleague with full access to make a new link.
    </Alert>
  )
}

/**
 * Shows a freshly issued submission link. The server returns the link exactly once (create and
 * regenerate), so the panel says so; reused by the regenerate-link action of the detail page.
 */
export function SubmissionLinkPanel({ link, created = false }: Props) {
  const url = link.submissionUrl
  if (url === null) return <LinkNotShown emailSent={link.emailSent} created={created} />
  return <IssuedLink url={url} expiresAt={link.expiresAt} emailSent={link.emailSent} />
}

function IssuedLink({ url, expiresAt, emailSent }: Readonly<{ url: string; expiresAt: string; emailSent: boolean }>) {
  const [copyState, setCopyState] = useState<'idle' | 'copied' | 'failed'>('idle')

  async function copy() {
    try {
      await navigator.clipboard.writeText(url)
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
          <Input id="submission-link" readOnly value={url} onFocus={(e) => e.target.select()} />
          <Button type="button" variant="secondary" onClick={() => void copy()}>
            {copyState === 'copied' ? <Check className="size-4" /> : <Copy className="size-4" />}
            {copyState === 'copied' ? 'Copied' : 'Copy link'}
          </Button>
        </div>
        {copyState === 'failed' && (
          <p role="alert" className="text-xs text-danger">
            Could not copy automatically. Select the link and copy it manually.
          </p>
        )}
      </div>
      <p className="text-sm text-muted-foreground">Expires {formatDateTime(expiresAt)} (NZ time).</p>
      <p className="text-sm">
        {emailSent
          ? 'The link was sent to the candidate by email.'
          : 'No email was sent. Share the link with the candidate yourself.'}
      </p>
      <Alert tone="warning" role="note" title="This link cannot be shown again. If it is lost, regenerate a new link (the old one stops working)." />
    </div>
  )
}
