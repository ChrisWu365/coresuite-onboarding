import { useNavigate, useRouterState } from '@tanstack/react-router'
import { useEffect, useRef, useState, type ComponentProps } from 'react'
import type { SearchSlot } from '@/components/layout/search-slot'
import { useTenants } from '@/components/layout/tenant-context'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { useChunk } from '@/lib/use-chunk'
import { useSearchAreas } from './search-areas'
import { SearchButton } from './search-button'
import type SearchDialog from './search-dialog'
import type { SearchOption } from './search-options'
import { useSearchShortcut } from './use-search-shortcut'

const loadDialog = () => import('./search-dialog')

function LoadFailed({ onDismiss }: Readonly<{ onDismiss: () => void }>) {
  return (
    <Alert
      tone="danger"
      title="The search could not be opened"
      className="fixed inset-x-3 top-3 z-50 mx-auto max-w-[600px] shadow-lg"
      action={
        <Button type="button" variant="secondary" size="sm" onClick={onDismiss}>
          Dismiss
        </Button>
      }
    >
      Reload the page when your work on it is saved, then try again.
    </Alert>
  )
}

/** The search of the company workspace: the button for the shell's slot (none without an area) and the box. */
export function useSearchBox() {
  const version = useTenants()?.active.accessVersion
  const may = useSearchAreas().length > 0
  const pathname = useRouterState({ select: (state) => state.location.pathname })
  const navigate = useNavigate()
  const [box, setBox] = useState<{ openedUnder: string | undefined; path: string }>()
  const [failed, setFailed] = useState(false)
  const origin = useRef<Element>(null)
  const next = useRef<SearchOption>(undefined)

  // AC-59.14: losing every area closes the box. So does another page (Back, Forward), also while its chunk is on the way.
  if (box && (!may || box.path !== pathname)) setBox(undefined)
  useEffect(() => {
    next.current = undefined
  }, [pathname])

  const open = (from: Element | null) => {
    origin.current = from
    next.current = undefined
    setFailed(false)
    setBox({ openedUnder: version, path: pathname })
  }
  useSearchShortcut(may, open)
  // Fetched in the background as soon as the member may search, so that nothing typed after the first opening is lost. A
  // failure there is silent; an opening fetches again and says so.
  const dialog = useChunk<typeof SearchDialog>(loadDialog, may, box !== undefined, () => {
    if (!box) return
    setBox(undefined)
    setFailed(true)
  })

  // The focus goes back first and only then the page changes, so that the one unsaved guard asks over the page and remembers
  // the right element.
  const onClosed: ComponentProps<typeof SearchDialog>['onClosed'] = (event) => {
    event.preventDefault()
    const from = origin.current
    const back = from instanceof HTMLElement && from.isConnected && from !== document.body ? from : document.querySelector('main')
    back?.focus()
    const chosen = next.current
    next.current = undefined
    if (chosen) void navigate(chosen.target)
  }

  const slot: SearchSlot | undefined = may ? (view) => <SearchButton view={view} onOpen={open} /> : undefined
  const element = (
    <>
      {dialog && (
        <dialog.Part
          open={box !== undefined}
          openedUnder={box?.openedUnder}
          onClose={() => setBox(undefined)}
          onClosed={onClosed}
          onOpen={(option) => {
            next.current = option
            setBox(undefined)
          }}
        />
      )}
      {failed && <LoadFailed onDismiss={() => setFailed(false)} />}
    </>
  )
  return { slot, element }
}
