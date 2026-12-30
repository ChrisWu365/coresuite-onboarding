import { describe, expect, it, vi } from 'vitest'
import { PART, runInParts, type PartResult, type RunOptions } from './activation-run'

const ids = (count: number) => Array.from({ length: count }, (_, i) => `id-${i}`)
const result = (part: readonly string[], outcome: (id: string) => PartResult['people'][number]['outcome'] = () => 'Done'): PartResult => {
  const people = part.map((candidateId) => ({ candidateId, fullName: candidateId, outcome: outcome(candidateId) }))
  const done = people.filter((p) => p.outcome === 'Done').length
  return { doneCount: done, emailCount: done, people }
}
function options(send: RunOptions['send'], over: Partial<RunOptions> = {}): RunOptions {
  return { send, stopped: () => false, gone: () => false, refusalOf: () => undefined, onPart: () => {}, ...over }
}
const counted = (outcomes: ReadonlyMap<string, string>, outcome: string) => [...outcomes.values()].filter((o) => o === outcome).length

describe('runInParts', () => {
  it('AC-62.12 sends at most 25 per request, one after another, in order, and adds the emails up', async () => {
    let running = 0
    const sent: string[][] = []
    const onPart = vi.fn()
    const run = await runInParts(
      ids(60),
      options(
        async (part) => {
          expect(++running).toBe(1)
          sent.push([...part])
          await Promise.resolve()
          running--
          return result(part)
        },
        { onPart },
      ),
    )
    expect(sent.map((part) => part.length)).toEqual([PART, PART, 10])
    expect(sent.flat()).toEqual(ids(60))
    expect(onPart.mock.calls.map(([, settled]) => settled as number)).toEqual([25, 50, 60])
    expect(run).toMatchObject({ end: 'finished', emailCount: 60 })
  })

  it('AC-62.19 sends the ids answered as not tried again, before the rest', async () => {
    const sent: string[][] = []
    const run = await runInParts(
      ids(30),
      options((part) => {
        sent.push([...part])
        return Promise.resolve(result(part, (id) => (sent.length === 1 && Number(id.slice(3)) >= 20 ? 'NotTried' : 'Done')))
      }),
    )
    expect(sent[1]).toEqual(ids(30).slice(20))
    expect(counted(run.outcomes, 'Done')).toBe(30)
  })

  it('AC-62.14 ends as lost when a response settles nobody, instead of sending for ever', async () => {
    const send = vi.fn((part: readonly string[]) => Promise.resolve(result(part, () => 'NotTried')))
    const run = await runInParts(ids(30), options(send))
    expect(send).toHaveBeenCalledTimes(1)
    expect(run.end).toBe('lost')
    expect(counted(run.outcomes, 'Unknown')).toBe(25)
    expect(counted(run.outcomes, 'NotTried')).toBe(5)
  })

  it('AC-62.14 marks the part in work as unknown and the rest as not tried when the connection is lost', async () => {
    let calls = 0
    const run = await runInParts(
      ids(60),
      options((part) => (++calls === 1 ? Promise.resolve(result(part)) : Promise.reject(new TypeError('offline')))),
    )
    expect(run.end).toBe('lost')
    expect([counted(run.outcomes, 'Done'), counted(run.outcomes, 'Unknown'), counted(run.outcomes, 'NotTried')]).toEqual([25, 25, 10])
  })

  it('AC-62.15 marks the refused part and the rest as not tried, with the message', async () => {
    const send = vi.fn(() => Promise.reject(new Error('refused')))
    const run = await runInParts(ids(30), options(send, { refusalOf: () => 'No.' }))
    expect(run).toMatchObject({ end: 'refused', refusal: 'No.' })
    expect(counted(run.outcomes, 'NotTried')).toBe(30)
    expect(send).toHaveBeenCalledTimes(1)
  })

  it('AC-62.12 Stop ends after the part in work', async () => {
    let stop = false
    const run = await runInParts(
      ids(60),
      options(
        (part) => {
          stop = true
          return Promise.resolve(result(part))
        },
        { stopped: () => stop },
      ),
    )
    expect(run.end).toBe('stopped')
    expect([counted(run.outcomes, 'Done'), counted(run.outcomes, 'NotTried')]).toEqual([25, 35])
  })

  it('AC-62.12 sends nothing more once the page has gone', async () => {
    let gone = false
    const send = vi.fn((part: readonly string[]) => {
      gone = true
      return Promise.resolve(result(part))
    })
    const run = await runInParts(ids(60), options(send, { gone: () => gone }))
    expect(send).toHaveBeenCalledTimes(1)
    expect(run.end).toBe('gone')
  })
})
