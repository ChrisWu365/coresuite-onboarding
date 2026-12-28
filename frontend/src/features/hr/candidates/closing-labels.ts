import { formatDate } from '@/features/hr/shared/format-date-time'
import type { CandidateDetail } from './candidates-api'

type Closing = NonNullable<CandidateDetail['closing']>
export type ClosingOutcome = Closing['outcome']
export type WithdrawalNotice = NonNullable<Closing['withdrewBy']>
export type OfferCondition = NonNullable<Closing['condition']>

export const outcomeLabels: Record<ClosingOutcome, string> = {
  Withdrew: 'The candidate withdrew',
  ConditionNotMet: 'A condition of the offer was not met',
  EnteredInError: 'Entered in error or duplicate',
}

export const noticeLabels: Record<WithdrawalNotice, string> = {
  Email: 'Email',
  TextMessage: 'Text message',
  Phone: 'Phone',
  InPerson: 'In person',
  Letter: 'Letter',
}

export const conditionLabels: Record<OfferCondition, string> = {
  RightToWork: 'Right to work',
  HsInduction: 'H&S induction not completed',
  Other: 'Another condition in the agreement',
}

const noticePhrases: Record<WithdrawalNotice, string> = {
  Email: 'by email',
  TextMessage: 'by text message',
  Phone: 'by phone',
  InPerson: 'in person',
  Letter: 'by letter',
}

const conditionPhrases: Record<OfferCondition, string> = {
  RightToWork: 'right to work',
  HsInduction: 'H&S induction not completed',
  Other: 'another condition in the agreement',
}

function outcomeSentence({ outcome, withdrewOn, withdrewBy, condition }: Closing): string {
  if (outcome === 'Withdrew' && withdrewOn && withdrewBy) {
    return `${outcomeLabels.Withdrew}. They told HR on ${formatDate(withdrewOn)} ${noticePhrases[withdrewBy]}.`
  }
  if (outcome === 'ConditionNotMet' && condition) return `${outcomeLabels.ConditionNotMet}: ${conditionPhrases[condition]}.`
  return `${outcomeLabels[outcome]}.`
}

/** AC-46.12: what the closed candidate's page says happened, with the note when there is one. */
export const closingText = (closing: Closing, note: string | null) => (note ? `${outcomeSentence(closing)} Note: ${note}` : outcomeSentence(closing))
