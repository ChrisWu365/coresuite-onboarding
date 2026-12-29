import { useRef, type FormEvent } from 'react'
import { z } from 'zod'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'

// Authenticator apps show the code in two groups, so pasted blanks are removed.
export const oneTimeCode = z
  .string()
  .transform((value) => value.replaceAll(/\s/g, ''))
  .pipe(z.string().regex(/^\d{6}$/, 'Type the 6 digits your authenticator app shows.'))

/** The message of a refusal that no field takes: a 409 is under `status`; a 503 may carry only its title. */
export function codeRefusal(error: unknown) {
  if (error instanceof ApiFieldError && error.status === 503) return error.fieldErrors.status?.[0] ?? error.message
  return errorMessage(error)
}

/** A double click sends one request: a second one would use up the code. Set before anything is awaited. */
export function useSendOnce() {
  const sending = useRef(false)
  return (event: FormEvent, submit: () => Promise<unknown>) => {
    event.preventDefault()
    if (sending.current) return
    sending.current = true
    void submit().finally(() => {
      sending.current = false
    })
  }
}
