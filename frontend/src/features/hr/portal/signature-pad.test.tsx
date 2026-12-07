import { fireEvent, render, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { SignaturePad } from './signature-pad'

const ctx = { fillRect: vi.fn(), beginPath: vi.fn(), moveTo: vi.fn(), lineTo: vi.fn(), stroke: vi.fn() }

beforeEach(() => {
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(ctx as unknown as CanvasRenderingContext2D)
  vi.spyOn(HTMLCanvasElement.prototype, 'toDataURL').mockReturnValue('data:image/png;base64,QUJD')
})

const area = () => screen.getByLabelText('Signature drawing area')

function stroke() {
  fireEvent.pointerDown(area(), { clientX: 10, clientY: 10, pointerId: 1 })
  fireEvent.pointerMove(area(), { clientX: 40, clientY: 30, pointerId: 1 })
  fireEvent.pointerUp(area(), { clientX: 40, clientY: 30, pointerId: 1 })
}

describe('SignaturePad', () => {
  it('AC-14.1 exports nothing while empty and stops touch scrolling', () => {
    const onChange = vi.fn()
    render(<SignaturePad onChange={onChange} />)

    expect(area().style.touchAction).toBe('none')
    expect(onChange).not.toHaveBeenCalled()
  })

  it('AC-14.2 exports raw base64 (no data: prefix) after a stroke', () => {
    const onChange = vi.fn()
    render(<SignaturePad onChange={onChange} />)

    stroke()

    expect(onChange).toHaveBeenCalledWith('QUJD')
  })

  it('does not count a tap without movement as a signature', () => {
    const onChange = vi.fn()
    render(<SignaturePad onChange={onChange} />)

    fireEvent.pointerDown(area(), { clientX: 5, clientY: 5, pointerId: 1 })
    fireEvent.pointerUp(area(), { clientX: 5, clientY: 5, pointerId: 1 })

    expect(onChange).not.toHaveBeenCalled()
  })

  it('Clear empties the pad and reports null', () => {
    const onChange = vi.fn()
    render(<SignaturePad onChange={onChange} />)
    stroke()

    fireEvent.click(screen.getByRole('button', { name: 'Clear' }))

    expect(onChange).toHaveBeenLastCalledWith(null)
    onChange.mockClear()
    fireEvent.pointerUp(area())
    expect(onChange).not.toHaveBeenCalled()
  })
})
