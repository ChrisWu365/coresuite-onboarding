import { fireEvent, render, screen } from '@testing-library/react'
import { createPortal } from 'react-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ClickableRow } from './clickable-row'

function setup() {
  const onOpen = vi.fn()
  render(
    <table>
      <tbody>
        <ClickableRow onOpen={onOpen}>
          <td>Plain cell</td>
          <td>
            <a href="#name">Name</a>
            <button type="button">
              <span>Edit</span>
            </button>
            <label>
              Pick <input type="checkbox" />
            </label>
            <div role="menu">
              <div role="menuitem">Item</div>
            </div>
          </td>
        </ClickableRow>
      </tbody>
    </table>,
  )
  return onOpen
}

afterEach(() => vi.restoreAllMocks())

describe('AC-47.17 clickable table row', () => {
  it('opens on a click anywhere else in the row', () => {
    const onOpen = setup()
    fireEvent.click(screen.getByText('Plain cell'))
    expect(onOpen).toHaveBeenCalledOnce()
  })

  it.each(['Name', 'Edit', 'Pick', 'Item'])('leaves a click on "%s" to that control', (text) => {
    const onOpen = setup()
    fireEvent.click(screen.getByText(text))
    expect(onOpen).not.toHaveBeenCalled()
  })

  it('opens nothing while text is selected, or for a modified click', () => {
    const onOpen = setup()
    fireEvent.click(screen.getByText('Plain cell'), { ctrlKey: true })
    vi.spyOn(globalThis, 'getSelection').mockReturnValue({ toString: () => 'Plain' } as Selection)
    fireEvent.click(screen.getByText('Plain cell'))
    expect(onOpen).not.toHaveBeenCalled()
  })

  // A dialog's plain text is no control, yet its click bubbles to the row through React.
  it('opens nothing for a click in a portal the row renders', () => {
    const onOpen = vi.fn()
    render(
      <table>
        <tbody>
          <ClickableRow onOpen={onOpen}>
            <td>{createPortal(<p>Dialog text</p>, document.body)}</td>
          </ClickableRow>
        </tbody>
      </table>,
    )
    fireEvent.click(screen.getByText('Dialog text'))
    expect(onOpen).not.toHaveBeenCalled()
  })

  it('has no role and no tab stop of its own', () => {
    setup()
    const row = screen.getByRole('row')
    expect(row.getAttribute('role')).toBeNull()
    expect(row.getAttribute('tabindex')).toBeNull()
  })
})
