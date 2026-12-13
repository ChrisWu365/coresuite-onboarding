import { useCallback, useEffect, useRef, type PointerEvent } from 'react'
import { Button } from '@/components/ui/button'

const padWidth = 600
const padHeight = 200
const pngPrefix = 'data:image/png;base64,'

/**
 * AC-14.1 / AC-14.2: a hand-drawn signature on a canvas (pointer events cover touch, pen and mouse).
 * `onChange` gets the PNG as raw base64 (the API takes no `data:` prefix) after each stroke, or `null` while the pad is empty.
 */
export function SignaturePad({ onChange }: Readonly<{ onChange: (png: string | null) => void }>) {
  const canvas = useRef<HTMLCanvasElement>(null)
  const drawing = useRef(false)
  const inked = useRef(false)

  const context = useCallback(() => canvas.current?.getContext('2d') ?? null, [])

  const reset = useCallback(() => {
    const ctx = context()
    if (!ctx) return
    // A white ground keeps the exported PNG readable on the white certificate page.
    ctx.fillStyle = '#ffffff'
    ctx.fillRect(0, 0, padWidth, padHeight)
    ctx.strokeStyle = '#0f172a'
    ctx.lineWidth = 2.5
    ctx.lineCap = 'round'
    ctx.lineJoin = 'round'
  }, [context])

  useEffect(reset, [reset])

  // The canvas is scaled by CSS, so pointer positions are mapped back to its own pixel grid.
  function point(event: PointerEvent<HTMLCanvasElement>) {
    const rect = event.currentTarget.getBoundingClientRect()
    const scaleX = rect.width ? padWidth / rect.width : 1
    const scaleY = rect.height ? padHeight / rect.height : 1
    return { x: (event.clientX - rect.left) * scaleX, y: (event.clientY - rect.top) * scaleY }
  }

  function start(event: PointerEvent<HTMLCanvasElement>) {
    const ctx = context()
    if (!ctx) return
    event.currentTarget.setPointerCapture?.(event.pointerId)
    drawing.current = true
    const { x, y } = point(event)
    ctx.beginPath()
    ctx.moveTo(x, y)
    ctx.lineTo(x, y)
    ctx.stroke()
  }

  function move(event: PointerEvent<HTMLCanvasElement>) {
    const ctx = context()
    if (!drawing.current || !ctx) return
    const { x, y } = point(event)
    ctx.lineTo(x, y)
    ctx.stroke()
    ctx.beginPath()
    ctx.moveTo(x, y)
    inked.current = true
  }

  function end() {
    if (!drawing.current) return
    drawing.current = false
    // A tap without any movement leaves only a dot: it does not count as a signature.
    if (inked.current && canvas.current) onChange(canvas.current.toDataURL('image/png').replace(pngPrefix, ''))
  }

  function clear() {
    drawing.current = false
    inked.current = false
    reset()
    onChange(null)
  }

  return (
    <div className="flex flex-col gap-2">
      <canvas
        ref={canvas}
        width={padWidth}
        height={padHeight}
        aria-label="Signature drawing area"
        className="w-full rounded-card border border-dashed border-border-strong bg-surface"
        // `touch-action: none` stops the page from scrolling while the finger draws.
        style={{ touchAction: 'none' }}
        onPointerDown={start}
        onPointerMove={move}
        onPointerUp={end}
        onPointerCancel={end}
        onPointerLeave={end}
      />
      <div className="flex items-center justify-between gap-3 text-[13px] text-muted-foreground">
        <span>Sign with your finger or mouse</span>
        <Button type="button" variant="ghost" size="sm" className="text-accent" onClick={clear}>
          Clear
        </Button>
      </div>
    </div>
  )
}
