import { cleanup } from '@testing-library/react'
import { afterEach, vi } from 'vitest'
import { fileListOf } from './choose-file'
import { resetRole } from './roles'
import { resetShows } from './sensitive'

// A browser resolves relative request URLs against the page; Node's Request (used under jsdom) does not.
// The API client uses baseUrl '/', so give it browser behaviour here.
class BrowserLikeRequest extends Request {
  constructor(input: RequestInfo | URL, init?: RequestInit) {
    super(typeof input === 'string' ? new URL(input, window.location.href) : input, init)
  }
}
vi.stubGlobal('Request', BrowserLikeRequest)

// openapi-fetch captures globalThis.fetch when the client module loads, so the stub must exist
// before any test imports it. Each test sets the response it needs with vi.mocked(fetch).
vi.stubGlobal('fetch', vi.fn())

// jsdom has no ResizeObserver; Radix form controls (the Switch inside a form) measure themselves with it.
vi.stubGlobal(
  'ResizeObserver',
  class {
    observe() {}
    unobserve() {}
    disconnect() {}
  },
)

// jsdom has no DataTransfer, which FileInput builds its empty file list from. Tests give inputs array-like lists.
vi.stubGlobal(
  'DataTransfer',
  class {
    files = fileListOf()
  },
)

// jsdom has no scrolling; the router restores scroll on navigation and would log "Not implemented".
window.scrollTo = () => {}

// pdf.js needs a real canvas and a worker, which jsdom has neither of: every test renders one blank page.
// Specs of the viewer itself replace this with their own mock.
vi.mock('@/features/hr/portal/pdf-render', () => ({
  openPdf: () => Promise.resolve({ numPages: 1, renderPage: () => Promise.resolve(), destroy: () => {} }),
}))

afterEach(() => {
  cleanup()
  resetRole()
  resetShows()
  localStorage.clear()
  sessionStorage.clear()
})
