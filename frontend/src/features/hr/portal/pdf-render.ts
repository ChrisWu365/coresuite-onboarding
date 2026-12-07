export type PdfPages = {
  numPages: number
  /** Draws page `pageNumber` onto `canvas`, scaled so its CSS width equals `cssWidth`. */
  renderPage: (pageNumber: number, canvas: HTMLCanvasElement, cssWidth: number) => Promise<void>
  destroy: () => void
}

const maxPixelRatio = 2

/** Opens a PDF with pdf.js. Loaded on demand: the library and its worker only matter on step 2. */
export async function openPdf(data: ArrayBuffer): Promise<PdfPages> {
  const pdfjs = await import('pdfjs-dist')
  const { default: workerSrc } = await import('pdfjs-dist/build/pdf.worker.min.mjs?url')
  pdfjs.GlobalWorkerOptions.workerSrc = workerSrc
  const task = pdfjs.getDocument({ data })
  const document = await task.promise

  return {
    numPages: document.numPages,
    async renderPage(pageNumber, canvas, cssWidth) {
      const page = await document.getPage(pageNumber)
      const base = page.getViewport({ scale: 1 })
      // Capped: at DPR 3 a page is 9x its CSS pixels, and a long agreement would exhaust a phone's canvas memory.
      const ratio = Math.min(window.devicePixelRatio || 1, maxPixelRatio)
      const viewport = page.getViewport({ scale: (cssWidth / base.width) * ratio })
      canvas.width = Math.floor(viewport.width)
      canvas.height = Math.floor(viewport.height)
      canvas.style.width = `${cssWidth}px`
      canvas.style.height = `${Math.floor(viewport.height / ratio)}px`
      await page.render({ canvas, viewport }).promise
      // Frees the page's decoded resources; the pixels stay on the canvas.
      page.cleanup()
    },
    destroy: () => void task.destroy(),
  }
}
