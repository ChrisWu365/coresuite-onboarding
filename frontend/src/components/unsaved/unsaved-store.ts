import type { UnsavedWording } from './unsaved-texts'

/** A question waiting for an answer. Without `form` it is about leaving the page, so it judges every registered form. */
export type Asked = Readonly<{ form: symbol | undefined; run: () => void; returnFocus: Element | null }>

export type Snapshot = Readonly<{ changed: boolean; asked: Asked | undefined; wording: UnsavedWording }>

/**
 * Which forms hold changed input (AC-48.14 to 48.20). It lives outside React state because the router asks synchronously,
 * possibly in the same tick a form changed.
 */
export function createUnsavedStore() {
  const forms = new Map<symbol, boolean>()
  // The forms whose changed input is being saved right now, each with what to ask about it.
  const running = new Map<symbol, UnsavedWording>()
  const listeners = new Set<() => void>()
  // One entry per `end()` still in force: disarming twice, or after `revive()`, changes nothing.
  const endings = new Set<symbol>()
  let bypassing = 0
  let asked: Asked | undefined
  let snapshot: Snapshot = { changed: false, asked: undefined, wording: 'discard' }

  /** While the app ends the page nothing counts as changed (AC-48.20). */
  const changed = (form?: symbol) => endings.size === 0 && (form ? forms.get(form) === true : [...forms.values()].includes(true))

  // Asked about one form, the question is about that form; about leaving the page (no `form`), about any running save.
  const wording = (form?: symbol): UnsavedWording =>
    [...running].find(([saving]) => (!form || saving === form) && changed(saving))?.[1] ?? 'discard'
  // Whether the navigation now held was held while a save ran.
  let heldRunning = false

  function emit() {
    // The question about a running save is only about not seeing its result. When the save ends, however it ends, the
    // question goes and nobody leaves, so that the result is seen (AC-54.24). Another form's question stays.
    if (asked && snapshot.asked === asked && snapshot.wording !== 'discard' && wording(asked.form) === 'discard') asked = undefined
    // A question whose input is gone (409, a finished save, a form that disappeared) goes with it; a wish to leave still holds.
    if (asked && !changed(asked.form)) {
      const { form, run } = asked
      asked = undefined
      if (!form && endings.size === 0) queueMicrotask(run)
    }
    const next = wording(asked?.form)
    if (snapshot.changed === changed() && snapshot.asked === asked && snapshot.wording === next) return
    snapshot = { changed: changed(), asked, wording: next }
    listeners.forEach((listener) => listener())
  }

  return {
    changed,
    subscribe: (listener: () => void) => {
      listeners.add(listener)
      return () => {
        listeners.delete(listener)
      }
    },
    snapshot: () => snapshot,
    set: (form: symbol, value: boolean, asks: UnsavedWording = 'discard') => {
      forms.set(form, value)
      if (asks === 'discard') running.delete(form)
      else running.set(form, asks)
      emit()
    },
    remove: (form: symbol) => {
      forms.delete(form)
      running.delete(form)
      emit()
    },
    ask: (form: symbol | undefined, run: () => void, returnFocus: Element | null = document.activeElement) => {
      asked = { form, run, returnFocus }
      emit()
    },
    keep: () => {
      asked = undefined
      emit()
    },
    discard: () => {
      const run = asked?.run
      asked = undefined
      emit()
      run?.()
    },
    /** Whether a navigation inside the app must ask first. */
    blocks: () => bypassing === 0 && changed(),
    /** A run that ends with its page part: a move within the page (another tab) must ask too (AC-62.12). */
    holdsPage: () => wording() === 'activating',
    /**
     * A navigation is being held. Noted here, as the router asks, and not in an effect: the save can end before React
     * has rendered the held navigation once.
     */
    hold: () => {
      heldRunning = wording() !== 'discard'
    },
    /** The held navigation was about a save that is over: it is dropped, so that the result is seen. */
    heldSaveEnded: () => heldRunning && wording() === 'discard',
    /** A move the app starts itself (after a save): it is not asked about, and the guard is back after it, also when it fails. */
    bypass: async <T>(move: () => Promise<T>): Promise<T> => {
      bypassing += 1
      try {
        return await move()
      } finally {
        bypassing -= 1
      }
    },
    end: (): (() => void) => {
      const ending = Symbol('ending')
      endings.add(ending)
      // Deferred: a full page load can be started while React renders.
      queueMicrotask(emit)
      return () => {
        if (endings.delete(ending)) emit()
      }
    },
    /** The browser brought the page back from its cache after it "ended". */
    revive: () => {
      endings.clear()
      emit()
    },
  }
}

export type UnsavedStore = ReturnType<typeof createUnsavedStore>
