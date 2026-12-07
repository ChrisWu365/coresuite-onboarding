import type { ContractTemplate, ContractTemplateDetail } from './contract-templates-api'

export function templateOf(over: Partial<ContractTemplate> = {}): ContractTemplate {
  return {
    id: 'ct-1',
    title: 'Casual employment agreement',
    isActive: true,
    latestVersion: 2,
    latestPublishedAt: '2026-12-03T01:00:00Z',
    updatedAt: '2026-12-03T01:00:00Z',
    ...over,
  }
}

export function templateDetailOf(over: Partial<ContractTemplate> = {}): ContractTemplateDetail {
  return {
    template: templateOf(over),
    versions: [
      { version: 2, fileName: 'agreement-v2.docx', documentId: 'd-2', publishedAt: '2026-12-03T01:00:00Z', publishedBy: 'admin@example.com', isLatest: true },
      { version: 1, fileName: 'agreement-v1.docx', documentId: 'd-1', publishedAt: '2026-12-01T01:00:00Z', publishedBy: 'other@example.com', isLatest: false },
    ],
  }
}

export const docx = (name = 'agreement.docx', size = 1024) => {
  const file = new File(['PK'], name, { type: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document' })
  Object.defineProperty(file, 'size', { value: size })
  return file
}
