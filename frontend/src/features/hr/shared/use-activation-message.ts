import { useRouter, useRouterState } from '@tanstack/react-router'

declare module '@tanstack/react-router' {
  interface HistoryState {
    /** AC-48.12: this view follows an activation. In the history entry, so reload, Back and Forward show the message again. */
    activated?: boolean
  }
}

/** Whether the current history entry follows an activation, and how to drop the message from it. */
export function useActivationMessage() {
  const router = useRouter()
  const shown = useRouterState({ select: (state) => state.location.state.activated === true })
  const dismiss = () =>
    void router.navigate({ to: '.', search: true, state: (state) => ({ ...state, activated: undefined }), replace: true, resetScroll: false })
  return { shown, dismiss }
}
