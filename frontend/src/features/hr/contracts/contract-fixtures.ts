import type { Contract } from './contracts-api'

const doc = (id: string, name: string): Contract['unsignedDocument'] => ({
  id,
  documentTypeId: 3,
  documentTypeCode: 'EmploymentContracts',
  originalFileName: name,
  sizeBytes: 1024,
  createdAt: '2026-12-01T00:00:00Z',
  updatedAt: '2026-12-01T00:00:00Z',
})

/** A contract that was just uploaded: ready to send, nothing sent or signed. */
export function contractOf(over: Partial<Contract> = {}): Contract {
  return {
    id: 'c-1',
    employeeId: 'e-1',
    title: 'Employment agreement',
    status: 'ReadyToSend',
    unsignedDocument: doc('d-1', 'agreement.pdf'),
    signedDocument: null,
    sentAt: null,
    signedAt: null,
    expiresOn: null,
    createdAt: '2026-12-01T00:00:00Z',
    ...over,
  }
}

export const signedDocument = doc('d-2', 'agreement-signed.pdf')
