import { Field } from '@/components/ui/field'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { maskIp, maskUserAgent } from '@/features/hr/shared/mask'
import { NoAccess } from '@/features/hr/shared/withheld'

const ipText = (e: Evidence, shown: boolean) => (shown || !e.ipAddress ? e.ipAddress : maskIp(e.ipAddress))

type Evidence = Readonly<{ signedAt: string; signedAtNz: string; method: string; typedName: string | null; ipAddress: string | null; userAgent: string }>

/**
 * The shared rows of a signature's audit trail (agreement AC-14.10, H&S induction AC-16.14), to sit inside a `dl`.
 * AC-28.2: the signer's IP address and user agent are partly masked until `shown`.
 * AC-31.13: with `ipWithheld` (no `sensitive_data.read`) the IP address row says so instead of showing a value.
 */
export function SignerEvidenceFields({ evidence: e, shown, ipWithheld = false }: Readonly<{ evidence: Evidence; shown: boolean; ipWithheld?: boolean }>) {
  return (
    <>
      <Field label="Signed at (UTC)">{formatDateTime(e.signedAt)}</Field>
      <Field label="Signed at (New Zealand)">{e.signedAtNz}</Field>
      <Field label="Method">{e.method}</Field>
      <Field label="Typed name">{e.typedName}</Field>
      <Field label="IP address">{ipWithheld ? <NoAccess /> : ipText(e, shown)}</Field>
      <Field label="User agent">{shown || !e.userAgent ? e.userAgent : maskUserAgent(e.userAgent)}</Field>
    </>
  )
}
