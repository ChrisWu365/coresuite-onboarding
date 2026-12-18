import type { components } from '@/api/schema'
import { completeOnboarding } from './onboarding'

type Schemas = components['schemas']
type Reply = { status: number; body?: unknown }

/** The full values the Show endpoints answer with in tests (the same person as `completeAdminOnboarding`). */
export const fullIdentity: Schemas['IdentityValues'] = { dateOfBirth: '1990-04-02', address: '1 Queen Street, Auckland' }
export const fullTaxAndBank: Schemas['TaxAndBankValues'] = {
  irdNumber: '049091850',
  taxCode: 'M SL',
  kiwiSaverStatus: 'Enrolled',
  kiwiSaverRate: 3.5,
  bankAccount: '12-3456-7890123-000',
}
export const fullEvidence: Schemas['SignerEvidenceValues'] = { ipAddress: '203.0.113.42', userAgent: 'Mozilla/5.0 (Windows NT 10.0)' }

/** Test switches: `fail` makes every Show endpoint answer 500; `calls` lists the Show requests as "<part or kind> <purpose>". Reset after every test. */
export const shows = { fail: false, calls: [] as string[] }
export const resetShows = () => {
  shows.fail = false
  shows.calls = []
}

/** A Show request: it writes a log entry but changes nothing a test of an action cares about. */
export const isShowCall = (call: { method: string; path: string }) => call.method === 'POST' && /\/(personal-details|health-details|pay-rate)$/.test(call.path)

export const emptyViews: Schemas['SensitiveViewPage'] = { items: [], hasMore: false }

export const viewEntry = (over: Partial<Schemas['SensitiveViewEntry']> = {}): Schemas['SensitiveViewEntry'] => ({
  id: '90000000-0000-4000-8000-000000000001',
  viewerEmail: 'admin@example.com',
  personal: true,
  health: false,
  pay: false,
  item: 'Tax and bank details',
  purpose: null,
  viewedAt: '2026-12-17T22:20:00Z',
  asCandidate: false,
  ...over,
})

/**
 * Answers the slice 41 endpoints (the view log and the Show calls) so a page test that serves other data does not have to;
 * returns undefined for every other request. `log` is what the view log lists.
 */
export function sensitiveReply(method: string, url: URL, body: unknown, log: Schemas['SensitiveViewPage'] = emptyViews): Reply | undefined {
  const path = url.pathname
  if (method === 'GET' && path.endsWith('/sensitive-views')) return { status: 200, body: log }
  if (method !== 'POST') return undefined
  const asked = body as { part?: string; purpose?: string } | undefined
  if (/\/(personal-details|health-details|pay-rate)$/.test(path)) {
    shows.calls.push(`${asked?.part ?? path.split('/').at(-1)} ${asked?.purpose ?? ''}`.trim())
    if (shows.fail) return { status: 500 }
  }
  if (path.endsWith('/health-details')) return { status: 200, body: { health: completeOnboarding.health } }
  if (path.endsWith('/pay-rate')) return { status: 200, body: { payRate: 22.5 } }
  if (!path.endsWith('/personal-details')) return undefined
  const candidate = path.includes('/candidates/')
  const part = asked?.part
  if (part === 'Identity' || part === 'PersonalDetails') return { status: 200, body: candidate ? { identity: fullIdentity } : { personalDetails: fullIdentity } }
  if (part === 'RightToWork') return { status: 200, body: { rightToWork: { visaExpiryDate: '2027-06-30' } } }
  if (part === 'TaxAndBank') return { status: 200, body: { taxAndBank: fullTaxAndBank } }
  if (part === 'Signature') return { status: 200, body: { signature: fullEvidence } }
  if (part === 'HsInduction') return { status: 200, body: { hsInduction: fullEvidence } }
  return undefined
}
