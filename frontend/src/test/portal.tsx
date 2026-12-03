import { fireEvent, screen } from '@testing-library/react'
import { vi } from 'vitest'
import type { PortalForm } from '@/features/hr/portal/portal-api'

export const token = 'tok-abc_123'

export const portalForm: PortalForm = {
  fullName: 'Ada Lovelace',
  positionTitle: 'Engineer',
  status: 'Draft',
  tokenExpiresAt: '2026-12-10T00:00:00Z',
  dateOfBirth: null,
  phone: null,
  address: null,
  emergencyContactName: null,
  emergencyContactPhone: null,
  emergencyContactRelationship: null,
  reviewNote: null,
  documents: [],
}

export const passport = {
  id: 'doc-1',
  documentTypeId: 2,
  documentTypeCode: 'IdDocs',
  originalFileName: 'passport.pdf',
  sizeBytes: 2048,
  createdAt: '2026-12-02T00:00:00Z',
  updatedAt: '2026-12-02T00:00:00Z',
}

export type PortalCall = { method: string; path: string; headers: Headers; body: unknown }
type Reply = { status: number; body?: unknown }

/** Answers the three public endpoints; any other request gets a 500, which the tests then notice. */
export function servePortal(handlers: { get?: () => Reply; submit?: (body: unknown) => Reply; upload?: () => Reply }) {
  const calls: PortalCall[] = []
  vi.mocked(fetch).mockImplementation(async (input) => {
    const request = input as Request
    const path = new URL(request.url).pathname
    const isJson = request.headers.get('Content-Type')?.includes('json')
    const body = isJson ? ((await request.clone().json()) as unknown) : undefined
    calls.push({ method: request.method, path, headers: request.headers, body })
    let reply: Reply = { status: 500 }
    if (request.method === 'GET' && path === `/api/public/candidates/${token}`) reply = handlers.get?.() ?? reply
    if (path === `/api/public/candidates/${token}/submit`) reply = handlers.submit?.(body) ?? reply
    if (path === `/api/public/candidates/${token}/documents`) reply = handlers.upload?.() ?? reply
    return new Response(reply.body === undefined ? null : JSON.stringify(reply.body), {
      status: reply.status,
      headers: { 'Content-Type': 'application/json' },
    })
  })
  return calls
}

export const fill = (label: string, value: string) =>
  fireEvent.change(screen.getByLabelText(label), { target: { value } })

export function fillAll(over: Record<string, string> = {}) {
  const values: Record<string, string> = {
    'Date of birth': '1990-04-02',
    Phone: '021 555 0100',
    Address: '1 Queen Street',
    'Emergency contact name': 'Charles Babbage',
    'Emergency contact phone': '021 555 0199',
    'Emergency contact relationship': 'Friend',
    ...over,
  }
  for (const [label, value] of Object.entries(values)) fill(label, value)
}
