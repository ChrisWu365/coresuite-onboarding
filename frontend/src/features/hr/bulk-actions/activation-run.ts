import type { ActivationOutcome, ActivationResult } from './activation-api'

/** The server takes at most this many in one activation request (AC-62.12). */
export const PART = 25

export type PartResult = ActivationResult
export type Outcomes = ReadonlyMap<string, ActivationOutcome>

export type RunOptions = Readonly<{
  send: (ids: readonly string[]) => Promise<PartResult>
  /** "Stop" was pressed: no further part is sent. */
  stopped: () => boolean
  /** The page has gone: nothing more is sent and nothing is reported. */
  gone: () => boolean
  /** The server's message when it answered that it did not do it (4xx); undefined when nobody knows what happened. */
  refusalOf: (error: unknown) => string | undefined
  /** After each answered part: the outcomes it settled, and how many people are settled in all. */
  onPart: (part: Outcomes, settled: number) => void
}>

export type Run = Readonly<{
  end: 'finished' | 'stopped' | 'refused' | 'lost' | 'gone'
  outcomes: Outcomes
  emailCount: number
  refusal?: string
}>

const settleAll = (outcomes: Map<string, ActivationOutcome>, ids: readonly string[], outcome: ActivationOutcome) => {
  for (const id of ids) outcomes.set(id, outcome)
}

/** Which of the ids sent the answer settles, and which the server did not start and want to be sent again. */
function read(part: readonly string[], result: PartResult) {
  const answered = new Map(result.people.map((person) => [person.candidateId, person.outcome]))
  const again = part.filter((id) => answered.get(id) === 'NotTried')
  const settled = new Map<string, ActivationOutcome>()
  for (const id of part) {
    const outcome = answered.get(id)
    if (outcome !== 'NotTried') settled.set(id, outcome ?? 'Unknown')
  }
  return { again, settled, useless: !part.some((id) => answered.has(id) && answered.get(id) !== 'NotTried') }
}

/** Sends the ids in parts, one after another, and ends with an outcome for every one of them (AC-62.12, 62.14). */
export async function runInParts(ids: readonly string[], { send, stopped, gone, refusalOf, onPart }: RunOptions): Promise<Run> {
  const outcomes = new Map<string, ActivationOutcome>()
  let queue = [...ids]
  let emailCount = 0
  const end = (how: Run['end'], refusal?: string): Run => ({ end: how, outcomes, emailCount, refusal })
  const lost = (part: readonly string[]) => {
    settleAll(outcomes, part, 'Unknown')
    settleAll(outcomes, queue.slice(part.length), 'NotTried')
    return end('lost')
  }
  while (queue.length > 0) {
    if (gone()) return end('gone')
    if (stopped()) {
      settleAll(outcomes, queue, 'NotTried')
      return end('stopped')
    }
    const part = queue.slice(0, PART)
    try {
      const result = await send(part)
      const { again, settled, useless } = read(part, result)
      // A defect guard: an answer that settles nobody would be asked for again for ever.
      if (useless) return lost(part)
      for (const [id, outcome] of settled) outcomes.set(id, outcome)
      emailCount += Number(result.emailCount)
      queue = [...again, ...queue.slice(part.length)]
      onPart(settled, outcomes.size)
    } catch (error) {
      if (gone()) return end('gone')
      const refusal = refusalOf(error)
      if (refusal === undefined) return lost(part)
      settleAll(outcomes, queue, 'NotTried')
      return end('refused', refusal)
    }
  }
  return end('finished')
}
