import type { PermissionKey } from '@/api/me-api'
import { useCan } from '@/components/layout/use-can'
import { agreementTypeIds } from './document-types'

/**
 * AC-31.12: the one place that says which permissions a download needs; the server decides the same way
 * (`GET documents/{id}/content`). Files of a person need `sensitive_data.read`; agreements also state the pay rate, so they
 * need `pay.read` too (the agreement document types, and every contract PDF); a template file needs only `contract_templates.read`
 * and an H&S version file only `hs.read`.
 */
export type FileKind = 'personal' | 'agreement' | 'contractTemplate' | 'hsVersion'

const needed: Record<FileKind, readonly PermissionKey[]> = {
  personal: ['sensitive_data.read'],
  agreement: ['sensitive_data.read', 'pay.read'],
  contractTemplate: ['contract_templates.read'],
  hsVersion: ['hs.read'],
}

export const useCanDownload = (kind: FileKind): boolean => useCan(...needed[kind])

/** For a list of files of mixed types: whether the caller may download the one of this document type. */
export function useCanDownloadType(): (documentTypeId: number | string) => boolean {
  const personal = useCanDownload('personal')
  const agreement = useCanDownload('agreement')
  return (documentTypeId) => (agreementTypeIds.includes(Number(documentTypeId)) ? agreement : personal)
}

/** AC-31.12 / AC-31.13: the short "No access" a value or a download slot shows when the caller lacks the permission; names, types and sizes stay visible. */
export function NoAccessLabel() {
  return <span className="text-[13px] font-normal text-muted-foreground">No access</span>
}
