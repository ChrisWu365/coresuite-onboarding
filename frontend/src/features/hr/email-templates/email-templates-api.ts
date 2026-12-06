import { ApiFieldError } from '@/api/api-field-error'
import { api } from '@/api/client'
import type { components } from '@/api/schema'

export type EmailTemplate = components['schemas']['EmailTemplateResponse']
export type EmailTemplatePreview = components['schemas']['EmailTemplatePreviewResponse']
export type TestEmailResult = components['schemas']['TestEmailResponse']
export type EmailTemplateDraft = components['schemas']['EmailTemplateDraftRequest']

export async function listEmailTemplates(): Promise<EmailTemplate[]> {
  const { data, error, response } = await api.GET('/api/admin/email-templates')
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 404 = unknown key. */
export async function getEmailTemplate(key: string): Promise<EmailTemplate> {
  const { data, error, response } = await api.GET('/api/admin/email-templates/{key}', { params: { path: { key } } })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 400 = field errors (`subject` / `body`), 409 = `version` is stale (message under `version`). */
export async function saveEmailTemplate(key: string, draft: EmailTemplateDraft, version: EmailTemplate['version']) {
  const { data, error, response } = await api.PUT('/api/admin/email-templates/{key}', {
    params: { path: { key } },
    body: { ...draft, version },
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** Renders an unsaved draft with sample data; 400 = field errors. */
export async function previewEmailTemplate(key: string, draft: EmailTemplateDraft): Promise<EmailTemplatePreview> {
  const { data, error, response } = await api.POST('/api/admin/email-templates/{key}/preview', {
    params: { path: { key } },
    body: draft,
  })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}

/** 400 = field errors; 502 = the email could not be sent (its message is mapped under `status`). */
export async function sendTestEmail(key: string, draft: EmailTemplateDraft): Promise<TestEmailResult> {
  const { data, error, response } = await api.POST('/api/admin/email-templates/{key}/test-email', {
    params: { path: { key } },
    body: draft,
  })
  if (data) return data
  if (response.status === 502) {
    throw new ApiFieldError({ errors: { status: [error?.detail ?? 'The test email could not be sent.'] } }, 502)
  }
  throw new ApiFieldError(error, response.status)
}

export async function resetEmailTemplate(key: string): Promise<EmailTemplate> {
  const { data, error, response } = await api.POST('/api/admin/email-templates/{key}/reset', { params: { path: { key } } })
  if (data) return data
  throw new ApiFieldError(error, response.status)
}
