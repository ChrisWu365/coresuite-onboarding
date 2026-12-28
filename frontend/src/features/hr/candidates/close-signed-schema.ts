import { z } from 'zod'
import { formatDate } from '@/features/hr/shared/format-date-time'
import { isIsoDate } from '@/features/hr/shared/iso-date'
import { nzToday } from '@/features/hr/shared/nz-today'
import type { CloseCandidateBody } from './candidates-api'
import type { ClosingOutcome, OfferCondition, WithdrawalNotice } from './closing-labels'

export type CloseSignedValues = {
  outcome: ClosingOutcome | '' | null
  toldOn: string
  toldBy: WithdrawalNotice | ''
  condition: OfferCondition | ''
  note: string
}

export const emptyCloseSigned: CloseSignedValues = { outcome: '', toldOn: '', toldBy: '', condition: '', note: '' }

export const closeSignedFields = ['outcome', 'toldOn', 'toldBy', 'condition', 'note'] as const

function missingNote({ outcome, condition }: CloseSignedValues): string | undefined {
  if (outcome === 'EnteredInError') return 'Say what was wrong.'
  if (outcome === 'ConditionNotMet' && condition === 'Other') return 'Name the condition.'
  return undefined
}

/**
 * AC-46.8 to 46.10 / AC-49.2: only the fields of the chosen outcome are judged. `signedDay` is the New Zealand day the
 * agreement was signed, or null for a candidate without a signature in the app (AC-49.10: no earliest day).
 */
export function closeSignedSchema(signedDay: string | null) {
  return z.custom<CloseSignedValues>().superRefine((values, context) => {
    const fail = (path: keyof CloseSignedValues, message: string) => context.addIssue({ code: 'custom', path: [path], message })
    const { outcome, toldOn, toldBy, condition, note } = values
    if (!outcome) return fail('outcome', 'Choose what happened.')
    if (outcome === 'Withdrew') {
      if (!isIsoDate(toldOn) || toldOn > nzToday() || (signedDay !== null && toldOn < signedDay)) {
        fail('toldOn', signedDay ? `The date must be between the day they signed (${formatDate(signedDay)}) and today.` : 'Enter a date that is not after today.')
      }
      if (!toldBy) fail('toldBy', 'Choose how they told you.')
    }
    if (outcome === 'ConditionNotMet' && !condition) fail('condition', 'Choose a condition.')
    const required = missingNote(values)
    if (required && !note.trim()) fail('note', required)
    else if (note.length > 500) fail('note', 'The note must be at most 500 characters.')
  })
}

/** Only the fields of the chosen outcome are sent, and no empty note (the server refuses anything else). */
export function closeSignedBody({ outcome, toldOn, toldBy, condition, note }: CloseSignedValues): CloseCandidateBody {
  return {
    outcome: outcome || undefined,
    ...(outcome === 'Withdrew' && { toldOn, toldBy: toldBy || undefined }),
    ...(outcome === 'ConditionNotMet' && { condition: condition || undefined }),
    ...(note.trim() && { note }),
  }
}
