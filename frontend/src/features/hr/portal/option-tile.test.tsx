import { fireEvent, render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { OptionTile } from './option-tile'

describe('OptionTile', () => {
  it('AC-25.6 AC-25.9 is a radio input inside a 44 px tile, selected by clicking the label', () => {
    const change = vi.fn()
    render(
      <fieldset>
        <legend>Pick</legend>
        <OptionTile name="x" value="a" checked={false} onChange={change}>
          Option A
        </OptionTile>
      </fieldset>,
    )

    const radio = screen.getByRole('radio', { name: 'Option A' })
    expect(radio.closest('label')!.className).toContain('min-h-11')
    fireEvent.click(screen.getByText('Option A'))
    expect(change).toHaveBeenCalledTimes(1)
  })

  it('AC-25.15 keeps the real radio reachable (not hidden) and marks the checked tile', () => {
    render(
      <OptionTile name="x" value="a" checked readOnly>
        Option A
      </OptionTile>,
    )

    const radio = screen.getByRole<HTMLInputElement>('radio', { name: 'Option A' })
    expect(radio.checked).toBe(true)
    expect(radio.className).not.toContain('sr-only')
    expect(radio.closest('label')!.className).toContain('has-[:checked]:border-accent')
  })
})
