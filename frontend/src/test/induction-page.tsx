import { fireEvent, screen, within } from '@testing-library/react'
import { afterEach, beforeEach, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { inductionOf, quizItem, readItem, stubScrolling } from '@/test/induction'
import { portalSummary, servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

/** Registers the hooks every step-3 spec needs; the spec itself must `vi.mock('@/auth/userManager')`. */
export function setupInductionPage() {
  const state = { scrolling: undefined as unknown as ReturnType<typeof stubScrolling> }
  beforeEach(() => {
    vi.mocked(fetch).mockReset()
    vi.mocked(getAccessToken).mockResolvedValue(null)
    state.scrolling = stubScrolling()
    const ctx = { fillRect: vi.fn(), beginPath: vi.fn(), moveTo: vi.fn(), lineTo: vi.fn(), stroke: vi.fn() }
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(ctx as unknown as CanvasRenderingContext2D)
    vi.spyOn(HTMLCanvasElement.prototype, 'toDataURL').mockReturnValue('data:image/png;base64,QUJD')
    Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:pdf'), revokeObjectURL: vi.fn() })
  })
  afterEach(() => state.scrolling.restore())
  return state
}

export const lockedGet = () => ({ status: 403, body: { title: 'x', reason: 'locked' } })
export const signed = { status: 'ContractSigned', hasSignedAgreement: true }
export const base = (items = [quizItem, readItem]): Parameters<typeof servePortal>[0] => ({
  get: lockedGet,
  summary: () => ({ status: 200, body: { ...portalSummary, ...signed } }),
  induction: () => ({ status: 200, body: inductionOf(items) }),
  inductionPdf: () => ({ status: 200, body: 'pdf' }),
})

export async function open(extra: Parameters<typeof servePortal>[0] = {}, items = [quizItem, readItem]) {
  const calls = servePortal({ ...base(items), ...extra })
  renderApp(`/onboard/${token}`)
  await screen.findByRole('heading', { name: 'Health & Safety induction' })
  return calls
}

export const doc = (title: string) => within(screen.getByRole('region', { name: title }))
export const answer = (question: number, option: string) => {
  const group = within(screen.getByRole('group', { name: new RegExp(`^${question}[.]`) }))
  fireEvent.click(group.getByLabelText(option))
}
export const submitQuiz = () => fireEvent.click(screen.getByRole('button', { name: 'Submit answers' }))

export function draw() {
  const pad = screen.getByLabelText('Signature drawing area')
  fireEvent.pointerDown(pad, { clientX: 1, clientY: 1, pointerId: 1 })
  fireEvent.pointerMove(pad, { clientX: 30, clientY: 20, pointerId: 1 })
  fireEvent.pointerUp(pad, { clientX: 30, clientY: 20, pointerId: 1 })
}
