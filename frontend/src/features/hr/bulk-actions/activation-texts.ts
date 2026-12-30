import { gets, later, some } from './bulk-counts'
import type { PersonRow } from './people-list'
import type { ActivationOutcome, ActivationPerson } from './activation-api'

const reasons: Record<ActivationOutcome, string> = {
  Done: '',
  AlreadyActivated: 'Already activated',
  NotReady: 'Not ready to activate',
  VisaExpired: 'Their work visa has expired',
  EmailTaken: 'An employee with this email already exists',
  SameEmail: 'Has the same email as another selected person',
  AlreadyRehired: 'Their former employment has already been continued',
  Busy: 'Somebody else is working with this record',
  Failed: 'Something went wrong; nothing was saved',
  Unknown: 'Unknown',
  NotTried: 'Not tried',
  NotFound: 'Not found',
}

const rows = (people: readonly ActivationPerson[]): PersonRow[] =>
  people.map((person) => ({ id: person.candidateId, name: person.fullName ?? 'Unknown person', why: reasons[person.outcome] }))

/** Everybody of the dialog, in the groups of the check and the result. */
export function groups(people: readonly ActivationPerson[]) {
  return {
    // Activated before this request: neither refused nor activated by it, and the heading says it all.
    before: rows(people.filter((p) => p.outcome === 'AlreadyActivated')).map((row) => ({ ...row, why: '' })),
    ok: rows(people.filter((p) => p.outcome === 'Done')),
    unknown: rows(people.filter((p) => p.outcome === 'Unknown')),
    left: rows(people.filter((p) => p.outcome === 'NotTried')),
    out: rows(people.filter((p) => !['Done', 'Unknown', 'NotTried', 'AlreadyActivated'].includes(p.outcome))),
  }
}

/** Somebody may be activated on another try. */
export const canCheckAgain = (people: readonly ActivationPerson[]) =>
  people.some((p) => p.outcome === 'Busy' || p.outcome === 'Failed' || p.outcome === 'Unknown')

/** AC-62.18: who is emailed. */
export function mailText(emails: number): string {
  if (emails === 0) return 'Nobody is emailed.'
  return `${gets(emails).slice(0, -1)}, because an H&S document is new or was updated.${later(emails)}`
}

/** AC-62.14 */
export function lostText(activated: number, unknown: number): string {
  const are = activated === 1 ? 'is' : 'are'
  // "0 people" would read as if nobody had been, which an earlier run may belie.
  const known = activated === 0 ? 'Nobody is known to be activated by this run.' : `${some(activated)} ${are} activated for certain.`
  return `${known} The connection was lost or the server had a problem, so for ${some(unknown)} it is not known. Check again: people who are already activated are left out.`
}
