import { useState } from 'react'
import { requestChanges, type CandidateDetail, type IssuedLink } from './candidates-api'
import { LinkResultDialog } from './link-result-dialog'
import { ReasonDialog } from './reason-dialog'

type Props = Readonly<{
  candidate: CandidateDetail
  onConflict: (message: string) => void
  onClose: () => void
}>

/** AC-46.22 / AC-46.23: the reason goes to the candidate by email; the dialog then turns into the result (AC-46.24). */
export function RequestChangesDialog({ candidate: c, onConflict, onClose }: Props) {
  const [link, setLink] = useState<IssuedLink>()

  if (link) return <LinkResultDialog title="Changes requested" link={link} to={c.email} onClose={onClose} />
  return (
    <ReasonDialog
      title="Request changes"
      description={`${c.fullName} gets this reason by email with a new link, and can correct their details and submit again. The old link stops working.`}
      hint="The candidate reads this text. Do not write health, identity or bank details: it is sent by email."
      confirmLabel="Request changes"
      busyLabel="Sending…"
      send={async (reason) => setLink((await requestChanges(c.id, reason)).link)}
      onConflict={onConflict}
      onClose={onClose}
    />
  )
}
