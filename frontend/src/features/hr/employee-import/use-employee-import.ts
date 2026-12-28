import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { dashboardQueryKey, employeesQueryKey, sitesQueryKey } from '@/api/query-keys'
import { maxImportBytes, previewImport, runImport, type ChosenFile, type ImportPreview, type ImportResult } from './employee-import-api'

/**
 * What the preview has to say about the last attempt: the result changed (409), the outcome is unknown (connection),
 * nothing was saved (503 busy or another refusal), or the file could not be checked again after a change.
 */
export type Notice =
  | Readonly<{ kind: 'changed' | 'lost' | 'busy' | 'unchecked' }>
  | Readonly<{ kind: 'refused'; message: string }>

const refusedFile = (error: unknown) => (error instanceof ApiFieldError && error.status === 400 ? error.fieldErrors.file?.[0] : undefined)

function checkFailure(error: unknown): string {
  if (error instanceof ApiFieldError && error.permissionDenied) return errorMessage(error)
  return refusedFile(error) ?? 'The file could not be checked. Check your connection and try again.'
}

/** Why the import did not answer with a result. Without a 4xx or a 503 nobody knows whether it was saved. */
function importFailure(error: unknown): Notice {
  const status = error instanceof ApiFieldError ? error.status : undefined
  if (status === 503) return { kind: 'busy' }
  if (status !== undefined && status < 500) return { kind: 'refused', message: errorMessage(error) }
  return { kind: 'lost' }
}

/** The steps of the import: choose a file, the preview the server makes of it, the result. */
export function useEmployeeImport() {
  const queryClient = useQueryClient()
  const [fileName, setFileName] = useState<string>()
  const [file, setFile] = useState<ChosenFile>()
  const [preview, setPreview] = useState<ImportPreview>()
  // Counts the previews shown: each new one is shown afresh, with its own tab and focus.
  const [checks, setChecks] = useState(0)
  const [checking, setChecking] = useState(false)
  const [fileError, setFileError] = useState<string>()
  const [retryable, setRetryable] = useState(false)
  const [notice, setNotice] = useState<Notice>()
  const [result, setResult] = useState<ImportResult>()
  const [startedOver, setStartedOver] = useState(false)
  // Only the latest choice or check may set the state: an older answer that arrives later is dropped.
  const latest = useRef(0)
  const sending = useRef(false)

  const importing = useMutation({
    mutationFn: ({ chosen, previewHash }: { chosen: ChosenFile; previewHash: string }) => runImport(chosen, previewHash),
    // Here and not at `mutate`, so the lists are also read again when the page was left. Whatever the answer: after a
    // lost connection the people may well have been saved.
    onSettled: () => {
      for (const queryKey of [employeesQueryKey, sitesQueryKey, dashboardQueryKey]) void queryClient.invalidateQueries({ queryKey })
    },
  })

  async function check(chosen: ChosenFile, after?: Notice) {
    const mine = ++latest.current
    const again = preview !== undefined
    setChecking(true)
    setFileError(undefined)
    setRetryable(false)
    setNotice(undefined)
    try {
      const next = await previewImport(chosen)
      if (mine !== latest.current) return
      setPreview(next)
      setChecks((count) => count + 1)
      setNotice(after)
    } catch (error) {
      if (mine !== latest.current) return
      if (again && !refusedFile(error)) {
        // The old preview stays on screen, with a way to check again.
        // After a 409 nothing was saved, also when checking once more fails too.
        setNotice(after || notice?.kind === 'unchecked' ? { kind: 'unchecked' } : { kind: 'lost' })
      } else {
        setPreview(undefined)
        setFileError(checkFailure(error))
        setRetryable(!refusedFile(error))
      }
    }
    setChecking(false)
  }

  function clear() {
    latest.current += 1
    setFileName(undefined)
    setFile(undefined)
    setPreview(undefined)
    setChecking(false)
    setFileError(undefined)
    setRetryable(false)
    setNotice(undefined)
  }

  async function choose(picked: File | undefined) {
    clear()
    if (!picked) return
    const mine = latest.current
    setFileName(picked.name)
    if (picked.size > maxImportBytes) {
      setFileError('The file is larger than 2 MB. Remove pictures and extra sheets, or split the list, and choose it again.')
      return
    }
    setChecking(true)
    let bytes: ArrayBuffer
    try {
      bytes = await picked.arrayBuffer()
    } catch {
      if (mine !== latest.current) return
      setChecking(false)
      setFileError('The file could not be read. Choose the file again.')
      return
    }
    if (mine !== latest.current) return
    const chosen = { name: picked.name, bytes }
    setFile(chosen)
    await check(chosen)
  }

  function run() {
    // A ref, because the second click of a double click comes before the button is disabled.
    if (sending.current || !file || !preview) return
    sending.current = true
    setNotice(undefined)
    importing.mutate(
      { chosen: file, previewHash: preview.previewHash },
      {
        onSuccess: setResult,
        onError: (error) => {
          if (error instanceof ApiFieldError && error.status === 409) {
            void check(file, { kind: 'changed' })
          } else if (refusedFile(error)) {
            clear()
            setStartedOver(true)
            setFileError(refusedFile(error))
          } else {
            setNotice(importFailure(error))
          }
        },
        onSettled: () => {
          sending.current = false
        },
      },
    )
  }

  return {
    fileName,
    preview,
    checks,
    checking,
    fileError,
    notice,
    result,
    startedOver,
    importing: importing.isPending,
    /** A chosen file that was not imported is unsaved input (AC-54.24). */
    unsaved: fileName !== undefined && result === undefined,
    choose,
    run,
    startOver: () => {
      clear()
      setStartedOver(true)
    },
    checkAgain: file ? () => void check(file) : undefined,
    canRetry: retryable,
  }
}

export type EmployeeImport = ReturnType<typeof useEmployeeImport>
