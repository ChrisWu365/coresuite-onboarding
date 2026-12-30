import { act, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { BulkFrame } from './bulk-frame'

/** The time of every event made from here on. */
let now = 0
beforeEach(() => {
  now = 10_000
  vi.spyOn(Date, 'now').mockImplementation(() => now)
})
afterEach(() => {
  vi.restoreAllMocks()
})

/** Radix listens for outside presses, and the frame returns the focus, a tick later. */
const tick = () => act(() => new Promise<void>((resolve) => setTimeout(resolve, 10)))

async function open(holdFocus = true) {
  const onClose = vi.fn()
  const onPress = vi.fn()
  render(
    <BulkFrame
      title="Frame"
      step="one"
      locked={false}
      holdFocus={holdFocus}
      onClose={onClose}
      onReturnFocus={() => undefined}
      footer={<button onClick={onPress}>Stop</button>}
    >
      <p>Body</p>
    </BulkFrame>,
  )
  await tick()
  const button = screen.getByRole('button', { name: 'Stop' })
  const overlay = document.querySelector<HTMLElement>('[data-slot="dialog-overlay"]')!
  const body = screen.getByText('Body').parentElement!
  /** A whole press beside the dialog: Radix may wait for the click before it closes. */
  const beside = async () => {
    fireEvent.pointerDown(overlay)
    fireEvent.click(overlay)
    await tick()
  }
  return { onClose, onPress, button, body, beside }
}

describe('the second click of a double click', () => {
  it('AC-62.12 presses no footer button; the third and later ones do, and so does a key', async () => {
    const { button, onPress } = await open()
    fireEvent.click(button, { detail: 2 })
    expect(onPress).not.toHaveBeenCalled()
    for (const detail of [3, 4, 0, 1]) fireEvent.click(button, { detail })
    expect(onPress).toHaveBeenCalledTimes(4)
  })

  it('AC-62.14 does not close by landing beside the dialog after a footer press; a later press does', async () => {
    const { button, beside, onClose } = await open()
    now += 1000
    fireEvent.click(button, { detail: 1 })
    now += 300
    await beside()
    expect(onClose).not.toHaveBeenCalled()
    now += 300
    await beside()
    expect(onClose).toHaveBeenCalled()
  })

  it('AC-62.6 does not close what the first click has just opened; a later press does', async () => {
    const { beside, onClose } = await open()
    now += 300
    await beside()
    expect(onClose).not.toHaveBeenCalled()
    now += 300
    await beside()
    expect(onClose).toHaveBeenCalled()
  })

  it('AC-53.3 leaves the other bulk dialogs as they were', async () => {
    const { button, beside, onClose, onPress } = await open(false)
    fireEvent.click(button, { detail: 2 })
    expect(onPress).toHaveBeenCalled()
    await beside()
    expect(onClose).toHaveBeenCalled()
  })
})

describe('the focus', () => {
  it('AC-62.12 comes back to the content when it goes to nothing', async () => {
    const { body } = await open()
    act(() => body.blur())
    await tick()
    expect(document.activeElement).toBe(body)
  })

  it('AC-62.12 stays where it was moved to', async () => {
    const { button } = await open()
    act(() => button.focus())
    await tick()
    expect(document.activeElement).toBe(button)
  })

  it('AC-53.3 is not moved in the other bulk dialogs', async () => {
    await open(false)
    act(() => (document.activeElement as HTMLElement).blur())
    await tick()
    expect(document.activeElement).toBe(document.body)
  })
})
