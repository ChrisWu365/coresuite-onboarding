import { createBrowserHistory } from '@tanstack/react-router'
import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { useEffect, useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { pageEnding } from '@/lib/page-ending'
import { discard, keepEditing, noQuestion, question, renderGuarded } from '@/test/unsaved'
import { useBypassUnsaved, useConfirmLeave, useUnsaved } from './use-unsaved'

const controls: { setShown?: (shown: boolean) => void; confirmLeave?: (leave: () => void) => void; bypass?: <T>(move: () => Promise<T>) => Promise<T> } = {}

function Form({ name, onClose }: Readonly<{ name: string; onClose: () => void }>) {
  const [value, setValue] = useState('')
  const requestClose = useUnsaved(value !== '')
  return (
    <div>
      <input aria-label={name} value={value} onChange={(event) => setValue(event.target.value)} />
      <button type="button" onClick={() => requestClose(onClose)}>{`Close ${name}`}</button>
    </div>
  )
}

function Harness({ onClose }: Readonly<{ onClose: () => void }>) {
  const [first, setFirst] = useState(true)
  const { confirmLeave } = useConfirmLeave()
  const bypass = useBypassUnsaved()
  // Handed to the tests, which press what a modal question would cover.
  useEffect(() => {
    Object.assign(controls, { setShown: setFirst, confirmLeave, bypass })
  }, [confirmLeave, bypass])
  return (
    <>
      {first && <Form name="first" onClose={() => { setFirst(false); onClose() }} />}
      <Form name="second" onClose={onClose} />
    </>
  )
}

async function setup(history?: ReturnType<typeof createBrowserHistory>) {
  const onClose = vi.fn()
  const router = renderGuarded(<Harness onClose={onClose} />, history)
  await screen.findByLabelText('first')
  return { router, onClose, path: () => router.state.location.pathname }
}

const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } })
const press = (name: string) => fireEvent.click(screen.getByRole('button', { name, hidden: true }))
const leave = () => fireEvent.click(screen.getByRole('link', { name: 'Leave the page', hidden: true }))
const input = (label: string) => screen.getByLabelText<HTMLInputElement>(label)
const beforeUnloadAsks = () => {
  const event = new Event('beforeunload', { cancelable: true })
  window.dispatchEvent(event)
  return event.defaultPrevented
}

describe('the unsaved input guard', () => {
  it('AC-48.14 keeps everything on "Keep editing" and on Escape, with "Keep editing" focused', async () => {
    const { onClose } = await setup()
    type('first', 'half')
    press('Close first')

    const asked = await question()
    expect(document.activeElement).toBe(asked.getByRole('button', { name: 'Keep editing' }))
    expect(asked.getByText('What you entered has not been saved.')).toBeTruthy()
    await keepEditing()
    await waitFor(() => expect(noQuestion()).toBe(true))
    press('Close first')
    fireEvent.keyDown((await question()).getByRole('button', { name: 'Keep editing' }), { key: 'Escape' })

    await waitFor(() => expect(noQuestion()).toBe(true))
    expect(input('first').value).toBe('half')
    expect(onClose).not.toHaveBeenCalled()
  })

  it('AC-48.14 AC-48.18 closing judges only that form; leaving the page judges every registered one', async () => {
    const { onClose, path } = await setup()
    type('second', 'kept')
    press('Close first')
    expect(onClose).toHaveBeenCalledOnce()
    act(() => controls.setShown!(true))
    type('first', 'gone')

    press('Close first')
    await discard()
    expect(onClose).toHaveBeenCalledTimes(2)
    leave()
    await keepEditing()
    expect(path()).toBe('/')
    leave()
    await discard()

    expect(await screen.findByRole('heading', { name: 'Other page' })).toBeTruthy()
    expect(noQuestion()).toBe(true)
  })

  it('AC-48.15 does not ask for input that was changed back', async () => {
    const { path } = await setup()
    type('first', 'x')
    type('first', '')
    leave()

    await waitFor(() => expect(path()).toBe('/other'))
    expect(noQuestion()).toBe(true)
  })

  it('AC-48.20 takes the question away with the form, and lets the held navigation through', async () => {
    const { path } = await setup()
    type('first', 'x')
    leave()
    await question()

    act(() => controls.setShown!(false))

    await waitFor(() => expect(path()).toBe('/other'))
    expect(noQuestion()).toBe(true)
  })

  it('AC-48.19 asks the browser only while something is changed, and restores the address on Back', async () => {
    window.history.replaceState(null, '', '/other')
    const history = createBrowserHistory()
    history.push('/')
    const { path } = await setup(history)
    expect(beforeUnloadAsks()).toBe(false)
    type('first', 'x')
    expect(beforeUnloadAsks()).toBe(true)

    act(() => window.history.back())
    await keepEditing()
    await waitFor(() => expect(window.location.pathname).toBe('/'))
    expect(path()).toBe('/')
    expect(input('first').value).toBe('x')
    act(() => window.history.back())
    await discard()

    await waitFor(() => expect(path()).toBe('/other'))
    expect(beforeUnloadAsks()).toBe(false)
    history.destroy()
  })

  it('AC-48.20 asks nothing while the app ends the page, drops an open question, and arms again when the move fails', async () => {
    const history = createBrowserHistory()
    history.replace('/')
    await setup(history)
    type('first', 'x')
    press('Close first')
    await question()

    let failed = () => {}
    act(() => {
      failed = pageEnding()
    })

    await waitFor(() => expect(noQuestion()).toBe(true))
    expect(beforeUnloadAsks()).toBe(false)
    act(() => failed())
    expect(beforeUnloadAsks()).toBe(true)
    act(() => {
      pageEnding()
    })
    act(() => {
      window.dispatchEvent(Object.assign(new Event('pageshow'), { persisted: true }))
    })
    expect(beforeUnloadAsks()).toBe(true)
    history.destroy()
  })

  it.each(['succeeds', 'fails'])('AC-48.16 lets the app’s own navigation through once and is armed again when it %s', async (outcome) => {
    const { router, path } = await setup()
    type('first', 'x')

    await act(async () => {
      await controls.bypass!(async () => {
        if (outcome === 'fails') throw new Error('no')
        await router.navigate({ to: '/' })
      }).catch(() => {})
    })
    leave()

    await question()
    expect(path()).toBe('/')
  })

  it('AC-48.17 confirmLeave runs at once with nothing changed, else only after Discard', async () => {
    await setup()
    const go = vi.fn()
    act(() => controls.confirmLeave!(go))
    expect(go).toHaveBeenCalledOnce()
    type('second', 'x')

    act(() => controls.confirmLeave!(go))
    await keepEditing()
    expect(go).toHaveBeenCalledOnce()
    act(() => controls.confirmLeave!(go))
    await discard()

    expect(go).toHaveBeenCalledTimes(2)
  })
})
