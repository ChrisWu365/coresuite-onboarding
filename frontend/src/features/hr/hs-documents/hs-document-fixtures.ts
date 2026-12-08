import type { EmployeeHsAcknowledgement, HsDocument, HsDocumentDetail } from './hs-documents-api'

export const pdfDocument = (id: string, name: string): HsDocument['currentDocument'] => ({
  id,
  documentTypeId: 5,
  documentTypeCode: 'HsDocs',
  originalFileName: name,
  sizeBytes: 2048,
  createdAt: '2026-12-01T00:00:00Z',
  updatedAt: '2026-12-01T00:00:00Z',
})

export function hsDocumentOf(over: Partial<HsDocument> = {}): HsDocument {
  return {
    id: 'h-1',
    title: 'Fire safety',
    description: 'Evacuation routes and drills.',
    isMandatory: true,
    isActive: true,
    currentVersion: 2,
    currentDocument: pdfDocument('d-2', 'fire-v2.pdf'),
    createdAt: '2026-12-01T00:00:00Z',
    pendingCount: 0,
    acknowledgedCount: 0,
    ...over,
  }
}

export function hsDetailOf(over: Partial<HsDocument> = {}): HsDocumentDetail {
  return {
    document: hsDocumentOf(over),
    versions: [
      { version: 2, document: pdfDocument('d-2', 'fire-v2.pdf'), publishedAt: '2026-12-03T01:00:00Z', sourceFormat: 'Pdf', quiz: null },
      { version: 1, document: pdfDocument('d-1', 'fire-v1.pdf'), publishedAt: '2026-12-01T01:00:00Z', sourceFormat: 'Pdf', quiz: null },
    ],
  }
}

export function acknowledgementOf(over: Partial<EmployeeHsAcknowledgement> = {}): EmployeeHsAcknowledgement {
  return {
    id: 'a-1',
    hsDocumentId: 'h-1',
    title: 'Fire safety',
    version: 2,
    status: 'Pending',
    isSuperseded: false,
    // 2026-12-05 23:30 UTC is 6 Dec 12:30 pm in Auckland (NZDT, UTC+13).
    assignedAt: '2026-12-05T23:30:00Z',
    acknowledgedAt: null,
    ...over,
  }
}

export const quizOf = (): NonNullable<HsDocumentDetail['versions'][number]['quiz']> =>
  [1, 2, 3].map((n) => ({ text: `Question ${n}?`, options: [`Right ${n}`, `Wrong ${n}`], correctOptionIndex: 0 }))
