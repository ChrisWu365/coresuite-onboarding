import { createBrowserHistory } from '@tanstack/react-router'
import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { useEffect, useState } from 'react'
import { afterEach, describe, expect, it } from 'vitest'
import { discard, keepEditing, noQuestion, question, renderGuarded } from '@/test/unsaved'
import { createUnsavedStore } from './unsaved-store'
import { useBypassUnsaved, useUnsaved } from './use-unsaved'

let bypass: ReturnType<typeof useBypassUnsaved>

function Form() {
  const [value, setValue] = useState('')
  useUnsaved(value !== '')
  const current = useBypassUnsaved()
  useEffect(() => {
    bypass = current
  }, [current])
  return <input aria-label="text" value={value} onChange={(event) => setValue(event.target.value)} />
}

let history: ReturnType<typeof createBrowserHistory>
afterEach(() => history.destroy())

/** The page "/" (with the form) on top of the given entries. */
async function setup(below: string[]) {
  const [first = '/', ...rest] = [...below, '/']
  window.history.replaceState(null, '', first)
  history = createBrowserHistory()
  // Pushes are queued, and ones of the same tick would become one entry.
  rest.forEach((path) => {
    history.push(path)
    history.flush()
  })
  const router = renderGuarded(<Form />, history, <Form />)
  const input = await screen.findByLabelText<HTMLInputElement>('text')
  fireEvent.change(input, { target: { value: 'x' } })
  return router
}

const index = () => (window.history.state as { __TSR_index: number }).__TSR_index
/** A traversal in jsdom is asynchronous, and so is the blocker that answers it. */
async function move(delta: number, to: number) {
  act(() => window.history.go(delta))
  await waitFor(() => expect(index()).toBe(to))
  await act(() => new Promise((resolve) => setTimeout(resolve, 20)))
}
const value = () => screen.getByLabelText<HTMLInputElement>('text').value
const agreesOn = async (router: ReturnType<typeof renderGuarded>, path: string) => {
  await waitFor(() => expect(window.location.pathname).toBe(path))
  expect(router.state.location.pathname).toBe(path)
}

describe('a second move in the history while the question is open (AC-48.17)', () => {
  it('AC-48.17 Back then Forward takes the question away, keeps the input and asks again on the next Back', async () => {
    const router = await setup(['/other'])
    await move(-1, 0)
    await question()

    await move(1, 1)

    await waitFor(() => expect(noQuestion()).toBe(true))
    await agreesOn(router, '/')
    expect(value()).toBe('x')
    await move(-1, 0)
    await keepEditing()
    await agreesOn(router, '/')
    expect(value()).toBe('x')
  })

  it('AC-48.17 Back twice onto the same page: the question goes, address and page agree, the input stays', async () => {
    const router = await setup(['/', '/other'])
    await move(-1, 1)
    await question()

    await move(-1, 0)

    await waitFor(() => expect(noQuestion()).toBe(true))
    await agreesOn(router, '/')
    expect(value()).toBe('x')
    // The guard is still armed, now from the older entry.
    await move(1, 1)
    await question()
    await discard()
    await agreesOn(router, '/other')
  })

  it.each(['Keep editing', 'Discard changes'])('AC-48.17 Back twice to another page, then %s', async (answer) => {
    const router = await setup(['/other', '/other'])
    await move(-1, 1)
    await question()
    await move(-1, 0)

    if (answer === 'Keep editing') {
      await keepEditing()
      await agreesOn(router, '/')
      expect(value()).toBe('x')
    } else {
      await discard()
      await agreesOn(router, '/other')
      expect(index()).toBe(0)
    }
    expect(noQuestion()).toBe(true)
  })
})

describe('the app moves on while a Back is held (AC-48.16, AC-48.17)', () => {
  const type = (text: string) => fireEvent.change(screen.getByLabelText('text'), { target: { value: text } })
  const settle = () => act(() => new Promise((resolve) => setTimeout(resolve, 50)))

  /** After the app's move: a changed form on the new page, Back, Keep editing, and Back once more. */
  async function guardsAgain(router: ReturnType<typeof renderGuarded>, path: string, at: number, below: number) {
    type('new')
    await move(-1, below)
    await keepEditing()
    await waitFor(() => expect(index()).toBe(at))
    await agreesOn(router, path)
    expect(value()).toBe('new')
    await settle()
    await move(-1, below)
    await question()
  }

  it('AC-48.16 a push is written after the page it was made from, not after the one Back showed', async () => {
    const router = await setup(['/other', '/other'])
    await move(-1, 1)
    await question()
    const entries = window.history.length

    await act(() => bypass(() => router.navigate({ to: '/other' as '/' })))
    await settle()

    await waitFor(() => expect(index()).toBe(3))
    await agreesOn(router, '/other')
    expect(window.history.length).toBe(entries + 1)
    expect(noQuestion()).toBe(true)
    await guardsAgain(router, '/other', 3, 2)
  })

  it('AC-48.16 a replace rewrites the page it was made from and keeps the entry below', async () => {
    const router = await setup(['/other', '/other'])
    await move(-1, 1)
    await question()

    await act(() => bypass(() => router.navigate({ to: '.', replace: true, state: (state) => ({ ...state, activated: true }) })))
    await settle()

    await waitFor(() => expect(index()).toBe(2))
    await agreesOn(router, '/')
    expect(noQuestion()).toBe(true)
    await move(-1, 1)
    expect(window.location.pathname).toBe('/other')
    await keepEditing()
    await agreesOn(router, '/')
  })

  it('AC-48.17 a move of the app that is not bypassed is asked about from the page itself', async () => {
    const router = await setup(['/other', '/other'])
    await move(-1, 1)
    await question()

    act(() => void router.navigate({ to: '/other' as '/' }))
    await settle()

    await waitFor(() => expect(index()).toBe(2))
    await keepEditing()
    await agreesOn(router, '/')
    expect(value()).toBe('x')
  })
})

describe('a Back while a link is held (AC-48.17)', () => {
  it('AC-48.17 to the same page drops the question, keeps the input and asks again on the next link', async () => {
    const router = await setup(['/'])
    const link = () => fireEvent.click(screen.getByRole('link', { name: 'Leave the page', hidden: true }))
    link()
    await question()

    await move(-1, 0)

    await waitFor(() => expect(noQuestion()).toBe(true))
    await agreesOn(router, '/')
    expect(value()).toBe('x')
    link()
    await question()
  })
})

describe('ending the page', () => {
  it('AC-48.20 a disarm that comes late, after the page was revived, or twice does nothing', () => {
    const store = createUnsavedStore()
    const form = Symbol('form')
    store.set(form, true)
    const late = store.end()
    store.revive()
    late()
    expect(store.changed()).toBe(true)

    const first = store.end()
    const second = store.end()
    first()
    first()
    expect(store.changed()).toBe(false)
    second()
    expect(store.changed()).toBe(true)
  })
})
