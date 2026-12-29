import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Tone } from '@/components/ui/badge'
import { StatusBadge, statusLabel, statusTone, type StatusKind } from './status-badge'

type Row = [status: string, label: string, tone: Tone]

// Every value of every kind, written out: a value missing here fails the type-check of `status-badge.tsx` first, and a
// changed label or tone fails here. The tone table is in docs/slices/21-design-system-and-shell.md.
const expected: Record<StatusKind, Row[]> = {
  candidate: [
    ['Draft', 'Draft', 'neutral'],
    ['Invited', 'Invited', 'warning'],
    ['DetailsSubmitted', 'Details submitted', 'warning'],
    ['PendingReview', 'Pending review', 'warning'],
    ['ContractReady', 'Contract ready', 'warning'],
    ['ContractSigned', 'Contract signed', 'success'],
    ['ReadyForActivation', 'Ready for activation', 'success'],
    ['Active', 'Active', 'success'],
    ['Closed', 'Closed', 'neutral'],
  ],
  employee: [
    ['OnboardingInProgress', 'Onboarding in progress', 'warning'],
    ['Active', 'Active', 'success'],
    ['OffboardingInProgress', 'Offboarding in progress', 'warning'],
    ['Inactive', 'Inactive', 'neutral'],
  ],
  assignment: [
    ['Active', 'Active', 'success'],
    ['Ended', 'Ended', 'neutral'],
  ],
  contract: [
    ['Draft', 'Draft', 'neutral'],
    ['ReadyToSend', 'Ready to send', 'neutral'],
    ['Sent', 'Sent', 'warning'],
    ['Signed', 'Signed', 'success'],
    ['Cancelled', 'Cancelled', 'neutral'],
    ['Expired', 'Expired', 'danger'],
  ],
  // Inactive is neutral, not red (changed on purpose in slice 21).
  activation: [
    ['Active', 'Active', 'success'],
    ['Inactive', 'Inactive', 'neutral'],
  ],
  hsAcknowledgement: [
    ['Pending', 'Pending', 'warning'],
    ['Acknowledged', 'Acknowledged', 'success'],
    ['Superseded', 'Superseded', 'neutral'],
  ],
  inductionDocument: [['Completed', 'Completed', 'success']],
  invitation: [['Expired', 'Expired', 'danger']],
  member: [['LastOwner', 'Last owner', 'warning']],
  twoFactor: [
    ['SetUp', 'Set up', 'success'],
    ['NotSetUp', 'Not set up', 'neutral'],
  ],
  tenant: [
    ['Trial', 'Trial', 'info'],
    ['Active', 'Active', 'success'],
    ['PastDue', 'Past due', 'warning'],
    ['Suspended', 'Suspended', 'danger'],
    ['Expired', 'Expired', 'danger'],
  ],
  email: [
    ['Pending', 'Pending', 'warning'],
    ['Sent', 'Sent', 'success'],
    ['Failed', 'Failed', 'danger'],
    ['Cancelled', 'Cancelled', 'neutral'],
  ],
  dataExport: [
    ['Prepared', 'Starting', 'info'],
    ['Running', 'Running', 'info'],
    ['Completed', 'Completed', 'success'],
    ['FilesMissing', 'Files missing', 'warning'],
    ['Stopped', 'Stopped', 'warning'],
    ['Failed', 'Failed', 'danger'],
    ['NotStarted', 'Not started', 'neutral'],
  ],
}

const cases = (Object.keys(expected) as StatusKind[]).flatMap((kind) => expected[kind].map((row) => [kind, ...row] as const))

describe('StatusBadge', () => {
  it.each(cases)('AC-21.3 %s / %s reads "%s" in the %s tone', (kind, status, label, tone) => {
    // The props are typed per kind; the table is checked as data, so cast at this one boundary.
    const props = { kind, status } as { kind: 'candidate'; status: 'Draft' }
    render(<StatusBadge {...props} />)

    expect(screen.getByText(label).getAttribute('data-tone')).toBe(tone)
    expect(statusLabel(kind as 'candidate', status as 'Draft')).toBe(label)
    expect(statusTone(kind as 'candidate', status as 'Draft')).toBe(tone)
  })
})
