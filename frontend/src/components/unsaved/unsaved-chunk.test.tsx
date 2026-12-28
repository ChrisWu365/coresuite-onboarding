import { fireEvent, screen, waitFor } from '@testing-library/react'
import { useState } from 'react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { renderGuarded } from '@/test/unsaved'
import { useUnsaved } from './use-unsaved'

// The question's chunk cannot be fetched: offline, or a deploy replaced the hashed files under an open tab.
const chunk = vi.hoisted(() => ({ requests: 0 }))
vi.mock('./unsaved-question', () => {
  chunk.requests += 1
  throw new Error('Failed to fetch dynamically imported module')
})

const closed = vi.fn()
function Form() {
  const [value, setValue] = useState('')
  const requestClose = useUnsaved(value !== '')
  return (
    <>
      <input aria-label="text" value={value} onChange={(event) => setValue(event.target.value)} />
      <button type="button" onClick={() => requestClose(closed)}>
        Close
      </button>
    </>
  )
}

afterEach(() => {
  vi.restoreAllMocks()
  closed.mockClear()
})

async function setup() {
  const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
  const router = renderGuarded(<Form />)
  fireEvent.change(await screen.findByLabelText('text'), { target: { value: 'half' } })
  return { confirm, router }
}
const input = () => screen.getByLabelText<HTMLInputElement>('text')
const close = () => fireEvent.click(screen.getByRole('button', { name: 'Close' }))
const leave = () => fireEvent.click(screen.getByRole('link', { name: 'Leave the page' }))
const asked = 'Discard changes?\nWhat you entered has not been saved.'

describe('the question cannot be loaded', () => {
  it('AC-48.14 fetches it as soon as a form is changed', async () => {
    await setup()
    await waitFor(() => expect(chunk.requests).toBeGreaterThan(0))
  })

  it('AC-48.14 asks with the browser instead: the input stays on "no", and "yes" closes', async () => {
    const { confirm } = await setup()

    close()
    await waitFor(() => expect(confirm).toHaveBeenCalledWith(asked))
    expect(input().value).toBe('half')
    expect(closed).not.toHaveBeenCalled()
    confirm.mockReturnValue(true)
    close()

    await waitFor(() => expect(closed).toHaveBeenCalledOnce())
  })

  it('AC-48.17 never leaves a held navigation stuck', async () => {
    const { confirm, router } = await setup()

    leave()
    await waitFor(() => expect(confirm).toHaveBeenCalledOnce())
    expect(router.state.location.pathname).toBe('/')
    expect(input().value).toBe('half')
    confirm.mockReturnValue(true)
    leave()

    expect(await screen.findByRole('heading', { name: 'Other page' })).toBeTruthy()
  })
})
