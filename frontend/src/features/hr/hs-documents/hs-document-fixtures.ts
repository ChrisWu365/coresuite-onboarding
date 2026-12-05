import type { HsDocument, HsDocumentDetail } from './hs-documents-api'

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
      { version: 2, document: pdfDocument('d-2', 'fire-v2.pdf'), publishedAt: '2026-12-03T01:00:00Z' },
      { version: 1, document: pdfDocument('d-1', 'fire-v1.pdf'), publishedAt: '2026-12-01T01:00:00Z' },
    ],
  }
}
