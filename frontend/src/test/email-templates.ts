import { mockApi } from '@/test/render-app'
import type { EmailTemplate } from '@/features/hr/email-templates/email-templates-api'

export function templateOf(over: Partial<EmailTemplate> = {}): EmailTemplate {
  return {
    key: 'Invitation',
    name: 'Candidate invitation',
    subject: 'Please complete your candidate details',
    body: 'Please open {{Link}} before {{ExpiresAt}}.',
    allowedPlaceholders: ['Name', 'Position', 'Link', 'ExpiresAt'],
    requiredPlaceholders: ['Link'],
    editedAt: null,
    editedByEmail: null,
    version: 7,
    ...over,
  }
}

export const defaultTemplate = templateOf({
  key: 'Default',
  name: 'Default layout',
  subject: null,
  body: 'Hello {{Name}},\n\n{{Content}}',
  allowedPlaceholders: ['Content', 'Name'],
  requiredPlaceholders: ['Content'],
})

type Call = { method: string; path: string; body: unknown }
export const problem = (errors: Record<string, string[]>) => ({ title: 'Validation', errors })

/** GET answers with `loaded`; every other call is recorded and answered by `answer`. */
export function mockTemplateApi(answer: (path: string, method: string) => { status: number; body?: unknown }, loaded = templateOf()) {
  const calls: Call[] = []
  mockApi((method, url, body) => {
    if (method === 'GET') return { status: 200, body: loaded }
    calls.push({ method, path: url.pathname, body })
    return answer(url.pathname, method)
  })
  return calls
}
