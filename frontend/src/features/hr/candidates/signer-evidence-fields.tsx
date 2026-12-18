import { Field } from '@/components/ui/field'
import type { components } from '@/api/schema'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { NoAccess } from '@/features/hr/shared/withheld'

type Evidence = Readonly<{ signedAt: string; signedAtNz: string; method: string; typedName: string | null; ipAddressMasked: string | null; userAgentMasked: string }>

/**
 * The shared rows of a signature's audit trail (agreement AC-14.10, H&S induction AC-16.14), to sit inside a `dl`.
 * AC-41.1: the signer's IP address and user agent are partly hidden until Show gave the full `values` (AC-41.2).
 * AC-31.13: with `ipWithheld` (no `sensitive_data.read`) the IP address row says so instead of showing a value.
 */
export function SignerEvidenceFields({ evidence: e, values, ipWithheld = false }: Readonly<{ evidence: Evidence; values?: components['schemas']['SignerEvidenceValues'] | null; ipWithheld?: boolean }>) {
  return (
    <>
      <Field label="Signed at (UTC)">{formatDateTime(e.signedAt)}</Field>
      <Field label="Signed at (New Zealand)">{e.signedAtNz}</Field>
      <Field label="Method">{e.method}</Field>
      <Field label="Typed name">{e.typedName}</Field>
      <Field label="IP address">{ipWithheld ? <NoAccess /> : values ? values.ipAddress : e.ipAddressMasked}</Field>
      <Field label="User agent">{values ? values.userAgent : e.userAgentMasked}</Field>
    </>
  )
}
