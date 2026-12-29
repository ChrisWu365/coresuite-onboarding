import type { BulkOutcome, BulkResult } from './bulk-actions-api'
import type { Step } from './use-bulk-flow'

export const some = (count: number) => `${count} ${count === 1 ? 'person' : 'people'}`

/** What one action says about its check and its result. */
export type ActionTexts = Readonly<{
  /** The confirm button, followed by the number of people. */
  confirm: string
  /** After "N people". */
  will: string
  did: string
  emails: (result: BulkResult) => string
  /** "Already at this site" or "Already has them". */
  alreadyAssigned: string
}>

/** AC-53.19: over 80 a day, the rest may follow on later days. */
function later(result: BulkResult): string {
  return Number(result.emailCount) > 80 ? ' If your email account has a daily limit, the rest go out on the following days.' : ''
}

function gets(emails: number): string {
  return `${some(emails)} ${emails === 1 ? 'gets' : 'get'} one email with a link.`
}

/** AC-53.17: how many emails an assignment sends. */
export function emailText(result: BulkResult): string {
  const emails = Number(result.emailCount)
  if (emails === 0) return 'Nobody gets a new email: a link email to them is already waiting.'
  return `${gets(emails)}${later(result)}`
}

/** AC-53.18: a new link replaces the earlier ones. */
export function linkEmailText(result: BulkResult): string {
  const warning = 'Their earlier links stop working. If someone needs a link sooner, copy one on their own page.'
  return `${gets(Number(result.emailCount))} ${warning}${later(result)}`
}

const outcomes: Record<Exclude<BulkOutcome, 'Done' | 'AlreadyAssigned'>, string> = {
  StartsLater: 'Their own start date is later',
  HasLeft: 'Has left',
  NotEligible: 'Offboarding or left',
  EmailWaiting: 'An email is already waiting',
  LinkRecent: 'Got a link in the last 24 hours',
  NotFound: 'Not found',
}

export function outcomeText(outcome: BulkOutcome, texts: ActionTexts): string {
  if (outcome === 'Done') return ''
  return outcome === 'AlreadyAssigned' ? texts.alreadyAssigned : outcomes[outcome]
}

/** What the live region says about this step. */
export function summary(step: Step, texts: ActionTexts): { headline?: string; text?: string } {
  if (step.name === 'checking') return { text: 'Checking…' }
  if (step.name === 'saving') return { text: 'Saving…' }
  if (step.name !== 'review' && step.name !== 'result') return {}
  const done = Number(step.result.doneCount)
  if (done === 0) {
    // Nothing happened, so nothing is said about emails or links.
    if (step.name === 'result') return { headline: 'Nothing was changed.' }
    return { headline: 'There is nobody to do this for.', text: 'Nothing will be changed.' }
  }
  const verb = step.name === 'result' ? texts.did : texts.will
  return { headline: `${some(done)} ${verb}.`, text: texts.emails(step.result) }
}
