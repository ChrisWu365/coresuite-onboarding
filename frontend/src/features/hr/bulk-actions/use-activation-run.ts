import { useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useRef, useState, type RefObject } from 'react'
import { ApiFieldError, errorMessage, permissionDeniedMessage } from '@/api/api-field-error'
import {
  candidatesQueryKey,
  dashboardQueryKey,
  emailOutboxPrefix,
  employeesQueryKey,
  hsDocumentsQueryKey,
  nextToActivateKey,
} from '@/api/query-keys'
import { activatePart, checkActivation, type ActivationOutcome, type ActivationResult } from './activation-api'
import { runInParts, type Run } from './activation-run'

export type Report = Readonly<{ people: ActivationResult['people']; emailCount: number; end: Run['end']; refusal?: string }>

export type Step =
  | Readonly<{ name: 'checking' }>
  /** `report`: what the last run said, kept when the check that follows it fails. */
  | Readonly<{ name: 'failed'; refusal?: string; report?: Report }>
  | Readonly<{ name: 'review'; result: ActivationResult }>
  | Readonly<{ name: 'running'; done: number; total: number; stopping: boolean }>
  | Readonly<{ name: 'result' | 'lost'; report: Report }>

/** These can never be activated (again), whoever asks: they leave the selection (AC-62.13). */
const finished: readonly ActivationOutcome[] = ['AlreadyActivated', 'NotReady', 'NotFound']

/** The server answered that it did not do it: a 4xx. Anything else may have happened after the commit. */
function refusalOf(error: unknown): string | undefined {
  if (!(error instanceof ApiFieldError)) return undefined
  const status = Number(error.status)
  if (status < 400 || status >= 500) return undefined
  return status === 403 ? permissionDeniedMessage : errorMessage(error)
}

/** What lives as long as the dialog, outside React state: the run reads it between two requests. */
function newRun() {
  return { alive: true, started: false, busy: false, stop: false, report: undefined as Report | undefined, abort: new AbortController(), leaving: new Set<string>() }
}

type RunState = ReturnType<typeof newRun>

/** Made on first use, not on every render. Only for effects and event handlers. */
const runOf = (ref: RefObject<RunState | undefined>) => (ref.current ??= newRun())

/**
 * The check, the run in parts and its result (AC-62.6 to 62.15). `onLeave` gets those who leave the selection when the dialog
 * goes away, closed or with the page.
 */
export function useActivationRun(ids: readonly string[], onLeave: (ids: readonly string[]) => void) {
  const queryClient = useQueryClient()
  const [step, setStep] = useState<Step>({ name: 'checking' })
  // A run has ended and reported: there is nothing left to cancel.
  const [ran, setRan] = useState(false)
  const state = useRef<RunState>(undefined)
  const leave = useRef(onLeave)
  useEffect(() => {
    leave.current = onLeave
  })

  const look = useCallback(async () => {
    const run = runOf(state)
    if (run.busy) return
    run.busy = true
    try {
      const result = await checkActivation(ids, run.abort.signal)
      for (const person of result.people) if (finished.includes(person.outcome)) run.leaving.add(person.candidateId)
      setStep({ name: 'review', result })
    } catch (error) {
      setStep({ name: 'failed', refusal: refusalOf(error), report: run.report })
    } finally {
      run.busy = false
    }
  }, [ids])

  useEffect(() => {
    const run = runOf(state)
    run.alive = true
    if (!run.started) {
      run.started = true
      void look()
    }
    return () => {
      run.alive = false
      // StrictMode mounts, unmounts and mounts at once: only an unmount that stays ends anything.
      queueMicrotask(() => {
        if (run.alive) return
        run.abort.abort()
        leave.current([...run.leaving])
      })
    }
  }, [look])

  const refresh = () => {
    const keys = [candidatesQueryKey, employeesQueryKey, dashboardQueryKey, hsDocumentsQueryKey, emailOutboxPrefix, nextToActivateKey]
    for (const queryKey of keys) void queryClient.invalidateQueries({ queryKey })
  }

  const activate = async (check: ActivationResult) => {
    const run = runOf(state)
    if (run.busy) return
    run.busy = true
    run.stop = false
    const send = check.people.filter((person) => person.outcome === 'Done').map((person) => person.candidateId)
    setStep({ name: 'running', done: 0, total: send.length, stopping: false })
    const done = await runInParts(send, {
      send: (part) => activatePart(part, run.abort.signal),
      stopped: () => run.stop,
      gone: () => !run.alive,
      refusalOf,
      onPart: (part, settled) => {
        for (const [id, outcome] of part) if (outcome === 'Done' || finished.includes(outcome)) run.leaving.add(id)
        setStep({ name: 'running', done: settled, total: send.length, stopping: run.stop })
      },
    })
    run.busy = false
    refresh()
    if (done.end === 'gone') return
    const people = check.people.map((person) => ({ ...person, outcome: done.outcomes.get(person.candidateId) ?? person.outcome }))
    const report = { people, emailCount: done.emailCount, end: done.end, refusal: done.refusal }
    run.report = report
    setRan(true)
    setStep({ name: done.end === 'lost' ? 'lost' : 'result', report })
  }

  return {
    step,
    ran,
    /** Everybody of the dialog again. */
    check: () => {
      setStep({ name: 'checking' })
      void look()
    },
    activate: (check: ActivationResult) => void activate(check),
    stop: () => {
      runOf(state).stop = true
      setStep((current) => (current.name === 'running' ? { ...current, stopping: true } : current))
    },
  }
}
