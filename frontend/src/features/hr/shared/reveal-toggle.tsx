import { useState } from 'react'
import { Eye, EyeOff } from 'lucide-react'
import { Button } from '@/components/ui/button'

/** One reveal state per card or group: masked on every render of the page, never stored (AC-28.7). */
export function useReveal() {
  const [shown, setShown] = useState(false)
  return { shown, toggle: () => setShown((value) => !value) }
}

/** AC-28.5: the ghost Show / Hide button of a card or group; `what` names it for screen readers ("tax and bank details"). */
export function RevealToggle({ what, shown, onToggle }: Readonly<{ what: string; shown: boolean; onToggle: () => void }>) {
  const Icon = shown ? EyeOff : Eye
  return (
    <Button type="button" variant="ghost" size="sm" aria-label={`${shown ? 'Hide' : 'Show'} ${what}`} onClick={onToggle}>
      <Icon aria-hidden />
      {shown ? 'Hide' : 'Show'}
    </Button>
  )
}
