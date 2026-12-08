import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AgreementViewer } from './agreement-viewer'
import { openPdf } from './pdf-render'

vi.mock('./pdf-render')

const renderPage = vi.fn()
const reply = (status: number, body?: string, reason?: string) =>
  vi.mocked(fetch).mockResolvedValue(new Response(status === 200 ? body : JSON.stringify({ title: 'x', reason }), { status }))

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  renderPage.mockReset().mockResolvedValue(undefined)
  vi.mocked(openPdf).mockResolvedValue({ numPages: 2, renderPage, destroy: vi.fn() })
})

describe('AgreementViewer', () => {
  it('AC-14.1 shows loading, then renders every page onto its own canvas', async () => {
    reply(200, 'pdf')
    render(<AgreementViewer token="t" onBlock={vi.fn()} />)
    expect(screen.getByRole('status').textContent).toContain('Loading')

    expect(await screen.findByLabelText('Agreement page 2 of 2')).toBeTruthy()
    await waitFor(() => expect(renderPage).toHaveBeenCalledTimes(2))
    expect(renderPage.mock.calls.map((call: unknown[]) => call[0] as number)).toEqual([1, 2])
  })

  it('shows an error with a retry that recovers', async () => {
    reply(500)
    render(<AgreementViewer token="t" onBlock={vi.fn()} />)
    expect(await screen.findByText(/could not show the agreement/)).toBeTruthy()

    reply(200, 'pdf')
    fireEvent.click(screen.getByRole('button', { name: 'Show agreement again' }))

    expect(await screen.findByLabelText('Agreement page 1 of 2')).toBeTruthy()
  })

  it('shows an error when a page cannot be drawn', async () => {
    reply(200, 'pdf')
    renderPage.mockRejectedValue(new Error('bad page'))
    render(<AgreementViewer token="t" onBlock={vi.fn()} />)

    expect(await screen.findByText(/could not show the agreement/)).toBeTruthy()
  })

  it('AC-13.18 hands an expired link to the page', async () => {
    reply(403, undefined, 'expired')
    const onBlock = vi.fn()
    render(<AgreementViewer token="t" onBlock={onBlock} />)

    await waitFor(() => expect(onBlock).toHaveBeenCalledWith('expired'))
  })

  describe('with IntersectionObserver', () => {
    type Callback = (entries: { isIntersecting: boolean; target: Element }[]) => void
    let callback: Callback | undefined
    const observed: Element[] = []

    beforeEach(() => {
      observed.length = 0
      callback = undefined
      vi.stubGlobal(
        'IntersectionObserver',
        class {
          constructor(cb: Callback) {
            // The first observer draws pages; the second one watches the end sentinel (AC-16.1).
            callback ??= cb
          }
          observe = (element: Element) => void observed.push(element)
          unobserve = vi.fn()
          disconnect = vi.fn()
        },
      )
    })
    // Not unstubAllGlobals: that would also drop the fetch stub of the test setup.
    afterEach(() => void Reflect.deleteProperty(globalThis, 'IntersectionObserver'))

    it('AC-14.1 draws a page only when it nears the viewport, once', async () => {
      reply(200, 'pdf')
      render(<AgreementViewer token="t" onBlock={vi.fn()} />)
      await screen.findByLabelText('Agreement page 2 of 2')
      await waitFor(() => expect(observed).toHaveLength(3))
      expect(renderPage).not.toHaveBeenCalled()

      callback?.([{ isIntersecting: false, target: observed[1]! }])
      expect(renderPage).not.toHaveBeenCalled()
      callback?.([{ isIntersecting: true, target: observed[1]! }])
      callback?.([{ isIntersecting: true, target: observed[1]! }])

      await waitFor(() => expect(renderPage).toHaveBeenCalledTimes(1))
      expect(renderPage.mock.calls[0]![0]).toBe(2)
    })

    it('releases the canvases and the document on unmount', async () => {
      const destroy = vi.fn()
      vi.mocked(openPdf).mockResolvedValue({ numPages: 1, renderPage, destroy })
      reply(200, 'pdf')
      const { unmount } = render(<AgreementViewer token="t" onBlock={vi.fn()} />)
      const canvas = await screen.findByLabelText<HTMLCanvasElement>('Agreement page 1 of 1')
      canvas.width = 800

      unmount()

      expect(canvas.width).toBe(0)
      expect(destroy).toHaveBeenCalled()
    })
  })
})
