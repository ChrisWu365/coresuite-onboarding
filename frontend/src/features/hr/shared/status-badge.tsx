import type { components } from '@/api/schema'
import { Badge, type Tone } from '@/components/ui/badge'

type Schemas = components['schemas']

/** The status values of every kind. The enum kinds come from the generated schema, so a new backend value fails the type-check here. */
type StatusOf = {
  candidate: Schemas['CandidateStatus']
  employee: Schemas['LifecycleStatus']
  assignment: 'Active' | 'Ended'
  contract: Schemas['ContractStatus']
  // Contract templates, H&S documents and sites: an inactive one is retired, not an error.
  activation: 'Active' | 'Inactive'
  // A pending row of an older H&S version reads "Superseded".
  hsAcknowledgement: Schemas['HsAcknowledgementStatus'] | 'Superseded'
  email: Schemas['EmailOutboxStatus']
  // A document of the candidate's H&S induction (public portal) the candidate has finished.
  inductionDocument: 'Completed'
  // An invitation is listed while open; one past its expiry still can be resent or revoked (AC-33.15).
  invitation: 'Expired'
  // The member who is the only Owner cannot leave, demote or remove themselves (AC-33.17).
  member: 'LastOwner'
  // A member's second sign-in step, on the platform Members card (AC-34.24).
  twoFactor: 'SetUp' | 'NotSetUp'
  // A company on the platform pages. `Expired` is shown next to its status once the last day has passed (AC-34.9).
  tenant: Schemas['TenantStatus'] | 'Expired'
  // An export of the company's data. `FilesMissing` is a completed one that could not read some files (AC-51.12).
  dataExport: Schemas['DataExportStatus'] | 'FilesMissing'
}

export type StatusKind = keyof StatusOf
type Entry = Readonly<{ label: string; tone: Tone }>

const activeOrInactive: Record<'Active' | 'Inactive', Entry> = {
  Active: { label: 'Active', tone: 'success' },
  Inactive: { label: 'Inactive', tone: 'neutral' },
}

// The one place that decides how a domain status reads and which tone it has (feature code never picks colours).
const entries: { [K in StatusKind]: Record<StatusOf[K], Entry> } = {
  candidate: {
    Draft: { label: 'Draft', tone: 'neutral' },
    Invited: { label: 'Invited', tone: 'warning' },
    DetailsSubmitted: { label: 'Details submitted', tone: 'warning' },
    PendingReview: { label: 'Pending review', tone: 'warning' },
    ContractReady: { label: 'Contract ready', tone: 'warning' },
    ContractSigned: { label: 'Contract signed', tone: 'success' },
    ReadyForActivation: { label: 'Ready for activation', tone: 'success' },
    Active: { label: 'Active', tone: 'success' },
    Closed: { label: 'Closed', tone: 'neutral' },
  },
  employee: {
    OnboardingInProgress: { label: 'Onboarding in progress', tone: 'warning' },
    Active: { label: 'Active', tone: 'success' },
    OffboardingInProgress: { label: 'Offboarding in progress', tone: 'warning' },
    Inactive: { label: 'Inactive', tone: 'neutral' },
  },
  assignment: {
    Active: { label: 'Active', tone: 'success' },
    Ended: { label: 'Ended', tone: 'neutral' },
  },
  contract: {
    Draft: { label: 'Draft', tone: 'neutral' },
    ReadyToSend: { label: 'Ready to send', tone: 'neutral' },
    Sent: { label: 'Sent', tone: 'warning' },
    Signed: { label: 'Signed', tone: 'success' },
    Cancelled: { label: 'Cancelled', tone: 'neutral' },
    Expired: { label: 'Expired', tone: 'danger' },
  },
  activation: activeOrInactive,
  hsAcknowledgement: {
    Pending: { label: 'Pending', tone: 'warning' },
    Acknowledged: { label: 'Acknowledged', tone: 'success' },
    Superseded: { label: 'Superseded', tone: 'neutral' },
  },
  inductionDocument: { Completed: { label: 'Completed', tone: 'success' } },
  invitation: { Expired: { label: 'Expired', tone: 'danger' } },
  member: { LastOwner: { label: 'Last owner', tone: 'warning' } },
  twoFactor: { SetUp: { label: 'Set up', tone: 'success' }, NotSetUp: { label: 'Not set up', tone: 'neutral' } },
  tenant: {
    Trial: { label: 'Trial', tone: 'info' },
    Active: { label: 'Active', tone: 'success' },
    PastDue: { label: 'Past due', tone: 'warning' },
    Suspended: { label: 'Suspended', tone: 'danger' },
    Expired: { label: 'Expired', tone: 'danger' },
    Leaving: { label: 'Leaving', tone: 'warning' },
  },
  dataExport: {
    Prepared: { label: 'Starting', tone: 'info' },
    Running: { label: 'Running', tone: 'info' },
    Completed: { label: 'Completed', tone: 'success' },
    FilesMissing: { label: 'Files missing', tone: 'warning' },
    Stopped: { label: 'Stopped', tone: 'warning' },
    Failed: { label: 'Failed', tone: 'danger' },
    NotStarted: { label: 'Not started', tone: 'neutral' },
  },
  email: {
    Pending: { label: 'Pending', tone: 'warning' },
    Sent: { label: 'Sent', tone: 'success' },
    Failed: { label: 'Failed', tone: 'danger' },
    Cancelled: { label: 'Cancelled', tone: 'neutral' },
  },
}

function entryOf<K extends StatusKind>(kind: K, status: StatusOf[K]): Entry {
  return (entries[kind] as Record<string, Entry>)[status] as Entry
}

/** The text a status shows (also used for filter tabs). */
export function statusLabel<K extends StatusKind>(kind: K, status: StatusOf[K]): string {
  return entryOf(kind, status).label
}

export function statusTone<K extends StatusKind>(kind: K, status: StatusOf[K]): Tone {
  return entryOf(kind, status).tone
}

type Props<K extends StatusKind> = Readonly<{ kind: K; status: StatusOf[K] }>

export function StatusBadge<K extends StatusKind>({ kind, status }: Props<K>) {
  const { label, tone } = entryOf(kind, status)
  return <Badge tone={tone}>{label}</Badge>
}
