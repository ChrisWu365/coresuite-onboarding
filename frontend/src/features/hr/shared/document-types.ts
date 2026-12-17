/** The fixed document types (backend `DocumentTypeIds`, ids 1-8). There is no types endpoint. */
export const documentTypes = [
  { id: 1, code: 'CandidateDocs', label: 'Candidate documents' },
  { id: 2, code: 'IdDocs', label: 'ID documents' },
  { id: 3, code: 'EmploymentContracts', label: 'Employment contracts' },
  { id: 4, code: 'SignedContracts', label: 'Signed contracts' },
  { id: 5, code: 'HsDocs', label: 'Health and safety documents' },
  { id: 6, code: 'Qualifications', label: 'Qualifications' },
  { id: 7, code: 'Other', label: 'Other' },
  { id: 8, code: 'RightToWork', label: 'Right to work proof' },
] as const

/** The proof of right to work the candidate uploads in the wizard (backend `DocumentTypeIds.RightToWork`). */
export const rightToWorkDocumentTypeId = 8

/** The generated and the signed employment contract (backend `DocumentTypeIds`): they state the pay rate. */
export const agreementTypeIds: readonly number[] = [3, 4]

export function documentTypeLabel(id: number | string): string {
  return documentTypes.find((type) => type.id === Number(id))?.label ?? `Type ${id}`
}

/** The audit history stores the type code. */
export function documentTypeLabelByCode(code: string): string {
  return documentTypes.find((type) => type.code === code)?.label ?? code
}

export type DocumentTypeOption = (typeof documentTypes)[number]

/** The only types a candidate may upload themselves (backend `DocumentTypeIds.AllowedForCandidates`). */
export const candidateDocumentTypes: readonly DocumentTypeOption[] = documentTypes.filter((type) =>
  ['CandidateDocs', 'IdDocs', 'Qualifications', 'Other'].includes(type.code),
)

/** The only types an admin may upload for an employee (backend `DocumentTypeIds.AllowedForEmployees`). */
export const employeeDocumentTypes: readonly DocumentTypeOption[] = documentTypes.filter((type) =>
  ['IdDocs', 'Qualifications', 'Other'].includes(type.code),
)
