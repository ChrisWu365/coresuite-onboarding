import { useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { ApiFieldError, errorMessage, permissionDeniedMessage } from '@/api/api-field-error'
import { dashboardQueryKey, emailOutboxPrefix, employeesQueryKey, hsDocumentsQueryKey, sitesQueryKey } from '@/api/query-keys'
import type { BulkResult } from './bulk-actions-api'

export type Step =
  | Readonly<{ name: 'form'; refusal?: string }>
  | Readonly<{ name: 'checking' | 'saving' | 'lost' | 'failed' }>
  | Readonly<{ name: 'review' | 'result'; result: BulkResult }>

/** The same request twice: once to look (`validateOnly`), once to do it. */
export type Send = (validateOnly: boolean) => Promise<BulkResult>

type Options = Readonly<{
  /** What a 404 says: the server's body names nothing. */
  missing?: string
  /** The choices of the form changed under us: ask for them again. */
  onRefused?: () => void
  /** Keys this action changes, beside the ones every action changes. */
  alsoChanges?: readonly (readonly string[])[]
}>

/** The message the form shows for a refusal, or undefined when the request simply failed. */
function refusalOf(error: unknown, missing: string | undefined): string | undefined {
  if (!(error instanceof ApiFieldError)) return undefined
  if (error.status === 403) return permissionDeniedMessage
  if (error.status === 404) return error.fieldErrors.status?.[0] ?? missing
  return error.status === 409 || error.status === 400 ? errorMessage(error) : undefined
}

/** The server answered that it did not do it: a 4xx. Anything else may have happened after the commit. */
const isRefused = (error: unknown) => error instanceof ApiFieldError && Number(error.status) >= 400 && Number(error.status) < 500

/** Form, check, confirm, result: the steps the three actions share (AC-53.7, 53.8, 53.12). */
export function useBulkFlow(first: Step, { missing, onRefused, alsoChanges = [] }: Options = {}) {
  const queryClient = useQueryClient()
  const [step, setStep] = useState<Step>(first)
  const send = useRef<Send>(undefined)
  // A second click can arrive before the button is gone.
  const busy = useRef(false)

  const refresh = () => {
    const keys = [employeesQueryKey, sitesQueryKey, hsDocumentsQueryKey, dashboardQueryKey, emailOutboxPrefix, ...alsoChanges]
    for (const queryKey of keys) void queryClient.invalidateQueries({ queryKey })
  }

  const request = async (validateOnly: boolean) => {
    if (busy.current || !send.current) return
    busy.current = true
    setStep({ name: validateOnly ? 'checking' : 'saving' })
    try {
      const result = await send.current(validateOnly)
      setStep({ name: validateOnly ? 'review' : 'result', result })
      if (!validateOnly) refresh()
    } catch (error) {
      const refusal = refusalOf(error, missing)
      if (refusal) {
        setStep({ name: 'form', refusal })
        onRefused?.()
      } else if (validateOnly || isRefused(error)) {
        setStep({ name: 'failed' })
      } else {
        // The request may have been saved: nobody knows until the next check.
        setStep({ name: 'lost' })
        refresh()
      }
    } finally {
      busy.current = false
    }
  }

  return {
    step,
    check: (next?: Send) => {
      if (next) send.current = next
      void request(true)
    },
    run: () => void request(false),
    back: () => setStep({ name: 'form' }),
  }
}

export type BulkFlow = ReturnType<typeof useBulkFlow>
