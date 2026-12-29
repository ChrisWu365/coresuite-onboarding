import { describe, expect, it, vi } from 'vitest'
import { createUnsavedStore } from './unsaved-store'

const sheet = Symbol('sheet')
const save = Symbol('import')

/** A changed sheet, and beside it a form whose save is running. */
function both() {
  const store = createUnsavedStore()
  store.set(sheet, true)
  store.set(save, true, 'running')
  return store
}

/** The two ways the save can end: everything saved, or the input still there. */
const endings = [
  ['saved', false],
  ['not saved', true],
] as const

describe('a changed form and a running save at once (AC-54.24)', () => {
  it.each(endings)('a question about leaving says "still running", and goes without leaving when the import is %s', async (_, changed) => {
    const store = both()
    const leave = vi.fn()
    store.ask(undefined, leave)
    expect(store.snapshot().wording).toBe('running')

    store.set(save, changed)
    await Promise.resolve()

    expect(store.snapshot().asked).toBeUndefined()
    expect(leave).not.toHaveBeenCalled()
  })

  it.each(endings)('a question of the other form is about its input, and stays when the import is %s', (_, changed) => {
    const store = both()
    const close = vi.fn()
    store.ask(sheet, close)
    expect(store.snapshot().wording).toBe('discard')

    store.set(save, changed)

    expect(store.snapshot().asked?.form).toBe(sheet)
    expect(store.snapshot().wording).toBe('discard')
    store.discard()
    expect(close).toHaveBeenCalledOnce()
  })

  it("the running form's own question says so and goes with its save", () => {
    const store = both()
    const close = vi.fn()
    store.ask(save, close)
    expect(store.snapshot().wording).toBe('running')

    store.set(save, true)

    expect(store.snapshot().asked).toBeUndefined()
    expect(close).not.toHaveBeenCalled()
  })

  it('end() during a running save drops the question without running it', async () => {
    const store = both()
    const leave = vi.fn()
    store.ask(undefined, leave)

    store.end()
    await Promise.resolve()
    await Promise.resolve()

    expect(store.snapshot()).toEqual({ changed: false, asked: undefined, wording: 'discard' })
    expect(leave).not.toHaveBeenCalled()
  })
})
