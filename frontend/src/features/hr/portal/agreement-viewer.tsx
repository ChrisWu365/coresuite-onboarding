import { useEffect, useRef, useState } from 'react'
import { Button } from '@/components/ui/button'
import { downloadPortalAgreement, PortalApiError, type PortalBlock } from './portal-api'
import { openPdf, type PdfPages } from './pdf-render'

const fallbackWidth = 600

/**
 * AC-14.1: the agreement PDF rendered page by page onto canvases as wide as the container (readable on a phone).
 * Pages are drawn one after another, so the first page shows before the rest; the unsigned draft download stays
 * available next to it, so a viewer failure never blocks the candidate from reading the agreement.
 */
export function AgreementViewer({
  token,
  onBlock,
  onLoaded,
}: Readonly<{ token: string; onBlock: (block: PortalBlock) => void; onLoaded?: (blob: Blob) => void }>) {
  const container = useRef<HTMLDivElement>(null)
  const [pdf, setPdf] = useState<PdfPages>()
  const [failed, setFailed] = useState(false)
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    let cancelled = false
    let opened: PdfPages | undefined
    downloadPortalAgreement(token)
      .then(async (blob) => {
        // The page reuses this download for "Download unsigned draft".
        if (!cancelled) onLoaded?.(blob)
        opened = await openPdf(await blob.arrayBuffer())
        if (cancelled) opened.destroy()
        else setPdf(opened)
      })
      .catch((caught: unknown) => {
        if (cancelled) return
        // The link expired meanwhile: the page changes instead of showing a viewer error.
        if (caught instanceof PortalApiError && caught.block) onBlock(caught.block)
        else setFailed(true)
      })
    return () => {
      cancelled = true
      opened?.destroy()
    }
  }, [token, attempt, onBlock, onLoaded])

  useEffect(() => {
    if (!pdf || !container.current) return
    let cancelled = false
    const doc = pdf
    const canvases = Array.from(container.current.querySelectorAll('canvas'))
    const width = container.current.clientWidth || fallbackWidth
    const drawn = new Set<number>()
    // One page at a time: a phone never holds several full-size renders in flight.
    let queue = Promise.resolve()

    function draw(index: number) {
      const canvas = canvases[index]
      if (!canvas || drawn.has(index)) return
      drawn.add(index)
      queue = queue.then(async () => {
        if (cancelled) return
        try {
          await doc.renderPage(index + 1, canvas, width)
        } catch {
          if (!cancelled) setFailed(true)
        }
      })
    }

    // Pages are drawn when they come near the viewport; without IntersectionObserver (old browsers, jsdom) all are drawn in order.
    let observer: IntersectionObserver | undefined
    if (typeof IntersectionObserver === 'undefined') {
      canvases.forEach((_, index) => draw(index))
    } else {
      const watcher = new IntersectionObserver(
        (entries) => {
          for (const entry of entries) {
            if (!entry.isIntersecting) continue
            watcher.unobserve(entry.target)
            draw(canvases.indexOf(entry.target as HTMLCanvasElement))
          }
        },
        { root: container.current, rootMargin: '400px 0px' },
      )
      observer = watcher
      canvases.forEach((canvas) => watcher.observe(canvas))
    }

    return () => {
      cancelled = true
      observer?.disconnect()
      // Setting the size to 0 frees the canvas backing store, which iOS Safari otherwise keeps (it has a hard memory budget).
      for (const canvas of canvases) {
        canvas.width = 0
        canvas.height = 0
      }
    }
  }, [pdf])

  function retry() {
    setFailed(false)
    setPdf(undefined)
    setAttempt((count) => count + 1)
  }

  if (failed) {
    return (
      <div className="flex flex-col items-start gap-2 rounded-md border border-amber-200 bg-amber-50 p-3 text-sm text-amber-800">
        <p>We could not show the agreement on this page. Download the draft below to read it, or try again.</p>
        <Button type="button" variant="outline" onClick={retry}>
          Show agreement again
        </Button>
      </div>
    )
  }
  if (!pdf) {
    return (
      <p role="status" className="text-sm text-slate-600">
        Loading the agreement…
      </p>
    )
  }
  return (
    <div ref={container} aria-label="Agreement pages" role="group" className="flex max-h-[70vh] flex-col gap-3 overflow-y-auto rounded-md border border-slate-200 bg-slate-100 p-2">
      {Array.from({ length: pdf.numPages }, (_, index) => (
        <canvas key={index} aria-label={`Agreement page ${index + 1} of ${pdf.numPages}`} className="w-full bg-white shadow-xs" style={{ aspectRatio: '1 / 1.414' }} />
      ))}
    </div>
  )
}
