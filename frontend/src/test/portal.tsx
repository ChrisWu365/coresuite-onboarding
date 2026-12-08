import { fireEvent, screen } from '@testing-library/react'
import { vi } from 'vitest'
import { completeOnboarding, emptyOnboarding } from './onboarding'
import type { PortalAgreement, PortalForm, PortalSummary } from '@/features/hr/portal/portal-api'

export const token = 'tok-abc_123'

export const portalForm: PortalForm = {
  fullName: 'Ada Lovelace',
  positionTitle: 'Engineer',
  status: 'Invited',
  tokenExpiresAt: '2026-12-10T00:00:00Z',
  dateOfBirth: null,
  phone: null,
  address: null,
  emergencyContactName: null,
  emergencyContactPhone: null,
  emergencyContactRelationship: null,
  reviewNote: null,
  documents: [],
  onboarding: emptyOnboarding,
  completedSteps: [],
}

export const portalAgreement: PortalAgreement = {
  title: 'Standard agreement',
  jobRole: 'Engineer',
  payRate: 28.5,
  startDate: '2026-12-14',
  generatedAt: '2026-12-03T01:00:00Z',
}

/** What the server returns for a finished candidate: only the last digits of the IRD number and bank account. */
export const portalSummary: PortalSummary = {
  fullName: 'Ada Lovelace',
  positionTitle: 'Engineer',
  status: 'PendingReview',
  submittedAt: '2026-12-03T01:00:00Z',
  legalFirstName: 'Augusta',
  legalMiddleName: null,
  legalLastName: 'Lovelace',
  dateOfBirth: '1990-04-02',
  phone: '021 555 0100',
  address: '1 Queen Street',
  emergencyContactName: 'Charles Babbage',
  emergencyContactPhone: '021 555 0199',
  emergencyContactRelationship: 'Friend',
  workRightsStatus: 'WorkVisa',
  visaExpiryDate: '2027-06-30',
  irdNumberLast3: '850',
  taxCode: 'M SL',
  kiwiSaverStatus: 'Enrolled',
  kiwiSaverRate: 3.5,
  bankAccountLast4: '0000',
  hasSignedAgreement: false,
  hasSignedHsAcknowledgement: false,
  health: { communicableIllness: false, skinCondition: false, allergies: true, chillerFitness: true, manualLifting: false },
  documents: [{ documentTypeCode: 'RightToWork', originalFileName: 'visa.pdf', uploadedAt: '2026-12-02T00:00:00Z' }],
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

/** Answers the public endpoints (`step` is any of the four PUTs); any other request gets a 500, which the tests then notice. */
export function servePortal(handlers: { get?: () => Reply; step?: (body: unknown, path: string) => Reply; submit?: (body: unknown) => Reply; upload?: () => Reply; summary?: () => Reply; agreement?: () => Reply; pdf?: () => Reply; sign?: (body: unknown, headers: Headers) => Reply; signed?: () => Reply; resend?: () => Reply | Promise<Reply>; induction?: () => Reply; inductionPdf?: (versionId: string) => Reply; quiz?: (body: unknown, versionId: string) => Reply; read?: (versionId: string) => Reply; inductionSign?: (body: unknown) => Reply; ack?: () => Reply }) {
  const calls: PortalCall[] = []
  vi.mocked(fetch).mockImplementation(async (input) => {
    const request = input as Request
    const path = new URL(request.url).pathname
    const isJson = request.headers.get('Content-Type')?.includes('json')
    const body = isJson ? ((await request.clone().json()) as unknown) : undefined
    calls.push({ method: request.method, path, headers: request.headers, body })
    let reply: Reply = { status: 500 }
    if (request.method === 'GET' && path === `/api/public/candidates/${token}`) reply = handlers.get?.() ?? reply
    if (request.method === 'PUT') reply = handlers.step?.(body, path) ?? reply
    if (path === `/api/public/candidates/${token}/submit`) reply = handlers.submit?.(body) ?? reply
    if (path === `/api/public/candidates/${token}/documents`) reply = handlers.upload?.() ?? reply
    if (path === `/api/public/candidates/${token}/summary`) reply = handlers.summary?.() ?? reply
    if (path === `/api/public/candidates/${token}/agreement`) reply = handlers.agreement?.() ?? reply
    if (path === `/api/public/candidates/${token}/agreement/pdf`) reply = handlers.pdf?.() ?? reply
    if (path === `/api/public/candidates/${token}/agreement/sign`) reply = handlers.sign?.(body, request.headers) ?? reply
    if (path === `/api/public/candidates/${token}/agreement/signed`) reply = handlers.signed?.() ?? reply
    const induction = `/api/public/candidates/${token}/induction`
    if (path === induction) reply = handlers.induction?.() ?? reply
    if (path === `${induction}/sign`) reply = handlers.inductionSign?.(body) ?? reply
    const version = new RegExp(`^${induction}/([^/]+)/(pdf|quiz|read)$`).exec(path)
    if (version?.[2] === 'pdf') reply = handlers.inductionPdf?.(version[1]!) ?? reply
    if (version?.[2] === 'quiz') reply = handlers.quiz?.(body, version[1]!) ?? reply
    if (version?.[2] === 'read') reply = handlers.read?.(version[1]!) ?? reply
    if (path === `/api/public/candidates/${token}/hs-acknowledgement/signed`) reply = handlers.ack?.() ?? reply
    if (path === `/api/public/candidates/${token}/resend-link`) reply = (await handlers.resend?.()) ?? reply
    return new Response(reply.body === undefined ? null : JSON.stringify(reply.body), {
      status: reply.status,
      headers: { 'Content-Type': 'application/json' },
    })
  })
  return calls
}

export const fill = (label: string, value: string) =>
  fireEvent.change(screen.getByLabelText(label), { target: { value } })

export const next = () => fireEvent.click(screen.getByRole('button', { name: 'Next' }))

/** A candidate who has saved every step and uploaded the proof. */
export const completeForm: PortalForm = {
  ...portalForm,
  dateOfBirth: '1990-04-02',
  phone: '021 555 0100',
  address: '1 Queen Street',
  emergencyContactName: 'Charles Babbage',
  emergencyContactPhone: '021 555 0199',
  emergencyContactRelationship: 'Friend',
  onboarding: completeOnboarding,
  completedSteps: ['Identity', 'RightToWork', 'TaxAndBank', 'Health'],
  documents: [{ ...passport, id: 'doc-8', documentTypeId: 8, documentTypeCode: 'RightToWork', originalFileName: 'visa.pdf' }],
}

/** The complete form reduced to a candidate who has saved only `completedSteps`, with no answers or documents yet. */
export const formAt = (completedSteps: PortalForm['completedSteps'], over: Partial<PortalForm> = {}): PortalForm => ({
  ...completeForm,
  onboarding: emptyOnboarding,
  documents: [],
  completedSteps,
  ...over,
})

export function fillIdentity(over: Record<string, string> = {}) {
  const values: Record<string, string> = {
    'Legal first name': 'Augusta',
    'Legal last name': 'Lovelace',
    'Date of birth': '1990-04-02',
    'Residential address': '1 Queen Street',
    'Mobile phone': '021 555 0100',
    'Emergency contact name': 'Charles Babbage',
    'Emergency contact relationship': 'Friend',
    'Emergency contact phone': '021 555 0199',
    ...over,
  }
  for (const [label, value] of Object.entries(values)) fill(label, value)
}

/** Serves `initial` and lets a test change what the next GET returns; every step answers 200. */
export function serveWizard(initial: PortalForm, extra: Parameters<typeof servePortal>[0] = {}) {
  const state = { form: initial }
  const calls = servePortal({
    get: () => ({ status: 200, body: state.form }),
    step: () => ({ status: 200, body: { completedSteps: state.form.completedSteps } }),
    ...extra,
  })
  return { state, calls, saves: () => calls.filter((call) => call.method === 'PUT') }
}
