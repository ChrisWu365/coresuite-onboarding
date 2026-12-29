import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { useContext, useEffect } from 'react'
import { describe, expect, it } from 'vitest'
import { noQuestion, renderGuarded } from '@/test/unsaved'
import { UnsavedContext } from './unsaved-context'
import type { UnsavedStore } from './unsaved-store'

const save = Symbol('import')
let store: UnsavedStore

function Saving() {
  const current = useContext(UnsavedContext)!
  useEffect(() => {
    store = current
    current.set(save, true, 'running')
  }, [current])
  return <h1>Saving</h1>
}

describe('a navigation held as the running save ends (AC-54.24)', () => {
  // Both before React renders either: no effect has seen the navigation held while the save ran.
  it.each([
    ['saved', false],
    ['not saved', true],
  ] as const)('stays on the page, without a question, when the input is %s', async (_, changed) => {
    const router = renderGuarded(<Saving />)
    await screen.findByRole('heading', { name: 'Saving' })

    await act(() => {
      fireEvent.click(screen.getByRole('link', { name: 'Leave the page' }))
      store.set(save, changed)
      return Promise.resolve()
    })
    await act(() => new Promise((resolve) => setTimeout(resolve)))

    await waitFor(() => expect(noQuestion()).toBe(true))
    expect(router.state.location.pathname).toBe('/')
  })
})
