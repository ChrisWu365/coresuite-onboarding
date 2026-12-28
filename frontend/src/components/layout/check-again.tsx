import { useQueryClient } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { meQueryOptions, type MeResponse } from '@/api/me-api'
import { Button } from '@/components/ui/button'
import { reloadPage } from './page-load'

/**
 * AC-37.10 / AC-37.13: asks `me` again. When a company with access comes back the page is loaded afresh (the application
 * opens); otherwise the line under the button says the answer is the same, and a failed request shows its own message.
 * The line is a live region, so the answer is announced.
 */
export function CheckAgain({
  noAccessNote,
  hasAccess,
  children,
}: Readonly<{ noAccessNote: string; hasAccess: (me: MeResponse) => boolean; /** Buttons beside this one. */ children?: ReactNode }>) {
  const queryClient = useQueryClient()
  const [state, setState] = useState<'idle' | 'checking' | 'same'>('idle')
  const [failure, setFailure] = useState<string>()

  async function check() {
    setState('checking')
    setFailure(undefined)
    try {
      const me = await queryClient.fetchQuery({ ...meQueryOptions, staleTime: 0 })
      if (hasAccess(me)) reloadPage()
      else setState('same')
    } catch (error) {
      setFailure(error instanceof Error ? error.message : 'Could not check. Please try again.')
      setState('idle')
    }
  }

  return (
    <>
      <div className="flex flex-wrap gap-2">
        <Button variant="secondary" disabled={state === 'checking'} onClick={() => void check()}>
          Check again
        </Button>
        {children}
      </div>
      <p role="status" className="min-h-5 text-[13px] text-muted-foreground">
        {state === 'checking' && 'Checking…'}
        {state === 'same' && noAccessNote}
      </p>
      {failure && (
        <p role="alert" className="text-sm text-danger">
          {failure}
        </p>
      )}
    </>
  )
}
