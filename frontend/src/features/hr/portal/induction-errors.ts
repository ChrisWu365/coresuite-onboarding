import { PortalApiError } from './portal-api'

const gone = 'Your Health and Safety induction can no longer be completed here. It may already be finished: reload this page to see where it stands.'

/**
 * AC-16.5 / AC-16.8 / AC-16.10: what the candidate reads when the server refuses an induction request. A 400 / 429
 * carries its own message; `no_induction` means the status moved on meanwhile; the rest is a generic retry hint.
 * Closed / expired links never get here: the caller swaps the page for the block.
 */
export function inductionErrorMessage(error: unknown, fallback: string): string {
  if (error instanceof PortalApiError) {
    if (error.status === 403 && error.reason === 'no_induction') return gone
    if (error.status === 400 || error.status === 429) {
      const messages = Object.values(error.fieldErrors).flat()
      if (messages.length > 0) return messages.join(' ')
    }
  }
  return fallback
}

/** "1", "1 and 3", "1, 2 and 4": the numbers of the questions answered wrongly (AC-16.3). */
export function listNumbers(numbers: readonly number[]): string {
  if (numbers.length <= 1) return numbers.join('')
  return `${numbers.slice(0, -1).join(', ')} and ${numbers.at(-1)}`
}
