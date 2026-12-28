import { useContext, useEffect, useMemo, useState } from 'react'
import { UnsavedContext } from './unsaved-context'
import type { UnsavedWording } from './unsaved-texts'

/**
 * One form's place in the guard. A sheet that closes in the parent makes it and hands it to the form inside, which reports
 * with `useReportUnsaved`.
 */
export function useUnsavedForm() {
  const store = useContext(UnsavedContext)
  const [id] = useState(() => Symbol('form'))
  return useMemo(
    () => ({
      id,
      /** X, Cancel, Escape and a click outside: closes at once unless this form holds changed input. */
      requestClose: (close: () => void) => {
        if (store?.changed(id)) store.ask(id, close)
        else close()
      },
    }),
    [store, id],
  )
}

export function useReportUnsaved({ id }: Readonly<{ id: symbol }>, changed: boolean, wording: UnsavedWording = 'discard') {
  const store = useContext(UnsavedContext)
  useEffect(() => store?.set(id, changed, wording), [store, id, changed, wording])
  // Apart from the effect above, so a change of value never looks like the form going away.
  useEffect(() => () => store?.remove(id), [store, id])
}

/** A form that reports itself. A form on the page uses only the report; a sheet or dialog also closes through the result. */
export function useUnsaved(changed: boolean) {
  const form = useUnsavedForm()
  useReportUnsaved(form, changed)
  return form.requestClose
}

/** For a move out of the app that the router does not see: sign out, another company, a plain link. */
export function useConfirmLeave() {
  const store = useContext(UnsavedContext)
  return useMemo(
    () => ({
      hasUnsaved: () => store?.changed() ?? false,
      /** `returnFocus`: where "Keep editing" goes back to, when what has the focus now is about to disappear (a menu item). */
      confirmLeave: (leave: () => void, returnFocus?: Element | null) => {
        if (store?.changed()) store.ask(undefined, leave, returnFocus ?? undefined)
        else leave()
      },
    }),
    [store],
  )
}

/** For a navigation the app starts itself after a save. */
export function useBypassUnsaved() {
  const store = useContext(UnsavedContext)
  return useMemo(() => <T,>(move: () => Promise<T>) => (store ? store.bypass(move) : move()), [store])
}
