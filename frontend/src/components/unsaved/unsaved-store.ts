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
  // The forms whose changed input is being saved right now.
  const running = new Set<symbol>()
  const listeners = new Set<() => void>()
  // One entry per `end()` still in force: disarming twice, or after `revive()`, changes nothing.
  const endings = new Set<symbol>()
  let bypassing = 0
  let asked: Asked | undefined
  let snapshot: Snapshot = { changed: false, asked: undefined, wording: 'discard' }

  /** While the app ends the page nothing counts as changed (AC-48.20). */
  const changed = (form?: symbol) => endings.size === 0 && (form ? forms.get(form) === true : [...forms.values()].includes(true))

  const wording = (): UnsavedWording => ([...running].some((form) => changed(form)) ? 'running' : 'discard')

  function emit() {
    // A question whose input is gone (409, a finished save, a form that disappeared) goes with it; a wish to leave still holds.
    if (asked && !changed(asked.form)) {
      const { form, run } = asked
      asked = undefined
      if (!form && endings.size === 0) queueMicrotask(run)
    }
    if (snapshot.changed === changed() && snapshot.asked === asked && snapshot.wording === wording()) return
    snapshot = { changed: changed(), asked, wording: wording() }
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
      if (asks === 'running') running.add(form)
      else running.delete(form)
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
