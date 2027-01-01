import { Check, Copy } from 'lucide-react'
import { useState } from 'react'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import type { IssuedLink } from './candidates-api'

type Props = Readonly<{
  link: IssuedLink
  /** The address the email goes to. */
  to: string
  /** A new candidate has no earlier link, so nothing mentions one. */
  created?: boolean
}>

/** AC-46.24: the one of three results of the email. A failed one never undid the saved change. */
function EmailResult({ email, problem, to, hasLink, created }: Readonly<{ email: IssuedLink['email']; problem: string | null; to: string; hasLink: boolean; created: boolean }>) {
  if (email === 'Sent') return <Alert tone="success" title="Email sent">{`The link was sent to ${to}.`}</Alert>
  if (email === 'NotRequested') {
    return (
      <Alert tone="info" title="No email was sent, because you chose not to">
        Copy the link and give it to the candidate yourself.
      </Alert>
    )
  }
  const stopped = created ? '' : ', and the old link no longer works'
  return (
    <Alert tone="danger" title="The email could not be sent">
      {problem && <p>{problem}</p>}
      <p>
        {hasLink
          ? 'The change is saved. Copy the link and give it to the candidate yourself.'
          : `The change is saved${stopped}. Ask a colleague with full access to make a new link.`}
      </p>
    </Alert>
  )
}

/**
 * The result of anything that issues a link, and the link itself, which the server returns exactly once. AC-31.23: without all
 * three permissions there is no link, because it opens everything the candidate entered.
 */
export function SubmissionLinkPanel({ link, to, created = false }: Props) {
  const url = link.submissionUrl
  return (
    <div className="flex flex-col gap-4">
      <EmailResult email={link.email} problem={link.emailProblem} to={to} hasLink={url !== null} created={created} />
      {url === null ? (
        <p className="text-sm text-muted-foreground">The link is not shown here because it opens details you do not have access to.</p>
      ) : (
        <CopyableLink url={url} expiresAt={link.expiresAt} created={created} />
      )}
    </div>
  )
}

function CopyableLink({ url, expiresAt, created }: Readonly<{ url: string; expiresAt: string; created: boolean }>) {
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
      <p role="note" className="text-[13px] text-muted-foreground">
        {created
          ? 'Valid for 7 days. This link cannot be shown again.'
          : 'Valid for 7 days. This link cannot be shown again, and the previous link no longer works.'}
      </p>
    </div>
  )
}
