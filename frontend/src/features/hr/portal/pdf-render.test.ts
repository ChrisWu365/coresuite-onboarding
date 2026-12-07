import { beforeEach, describe, expect, it, vi } from 'vitest'

const cleanup = vi.fn()
const render = vi.fn()
const getViewport = vi.fn(({ scale }: { scale: number }) => ({ width: 600 * scale, height: 800 * scale }))
const destroy = vi.fn()

vi.mock('pdfjs-dist', () => ({
  GlobalWorkerOptions: {},
  getDocument: () => ({
    promise: Promise.resolve({ numPages: 3, getPage: () => Promise.resolve({ getViewport, render, cleanup }) }),
    destroy,
  }),
}))
vi.mock('pdfjs-dist/build/pdf.worker.min.mjs?url', () => ({ default: 'worker.js' }))

beforeEach(() => {
  render.mockReset().mockReturnValue({ promise: Promise.resolve() })
  cleanup.mockReset()
})

describe('openPdf', () => {
  it('caps the pixel ratio at 2, fits the width and cleans up each page', async () => {
    const { openPdf } = await vi.importActual<typeof import('./pdf-render')>('./pdf-render')
    vi.stubGlobal('devicePixelRatio', 3)
    const pdf = await openPdf(new ArrayBuffer(1))
    const canvas = document.createElement('canvas')

    await pdf.renderPage(1, canvas, 300)

    expect(pdf.numPages).toBe(3)
    expect(canvas.width).toBe(600)
    expect(canvas.style.width).toBe('300px')
    expect(cleanup).toHaveBeenCalledTimes(1)
    pdf.destroy()
    expect(destroy).toHaveBeenCalled()
    vi.stubGlobal('devicePixelRatio', 1)
  })
})
