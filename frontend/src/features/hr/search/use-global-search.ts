import { useQuery } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { searchCompany, type SearchResponse } from './search-api'

export const pauseMs = 300
export const slowMs = 3000
export const minLength = 2

type Answer = Readonly<{ text: string; found: SearchResponse }>

/**
 * The text typed, the one request per pause in typing and the answer shown. The query is keyed by the text, so a late older
 * answer can never replace a newer one, and leaving a key aborts its request. The attempt number makes "Try again" a new
 * request while the first one still runs.
 */
export function useGlobalSearch() {
  const [typed, setTyped] = useState('')
  const [committed, setCommitted] = useState('')
  const [attempt, setAttempt] = useState(0)
  const [kept, setKept] = useState<Answer>()
  const [slowRequest, setSlowRequest] = useState('')
  const text = typed.trim()
  const long = text.length >= minLength

  useEffect(() => {
    if (!long) return
    const timer = setTimeout(() => setCommitted(text), pauseMs)
    return () => clearTimeout(timer)
  }, [text, long])

  const query = useQuery({
    queryKey: ['search', committed, attempt],
    queryFn: async ({ signal }): Promise<Answer> => ({ text: committed, found: await searchCompany(committed, signal) }),
    enabled: committed !== '',
    gcTime: 0,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
  })

  // The last answer stays on screen (marked old) while the next is on its way; below the minimum it goes.
  if (!long && kept) setKept(undefined)
  else if (long && query.data && query.data !== kept) setKept(query.data)

  const answer = long ? (query.data ?? kept) : undefined
  const failed = long && committed === text && query.isError
  const waiting = long && committed === text && !query.data && !query.isError
  const request = `${attempt} ${committed}`
  // Another request starts its own 3 seconds, also for a text that was slow before.
  if (slowRequest !== '' && slowRequest !== request) setSlowRequest('')

  useEffect(() => {
    if (!waiting) return
    const timer = setTimeout(() => setSlowRequest(request), slowMs)
    return () => clearTimeout(timer)
  }, [waiting, request])

  return {
    typed,
    text,
    long,
    answer,
    failed,
    slow: waiting && slowRequest === request,
    /** The answer shown belongs to another text than the one in the field (also during the pause). */
    pending: answer !== undefined && answer.text !== text,
    type(value: string) {
      setTyped(value)
      if (value.trim().length < minLength) setCommitted('')
    },
    sendNow() {
      if (long) setCommitted(text)
    },
    retry() {
      setAttempt((n) => n + 1)
    },
  }
}
