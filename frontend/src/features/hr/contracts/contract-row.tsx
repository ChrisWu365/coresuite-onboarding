import { Download } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { TableCell, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { NoAccessLabel } from '@/features/hr/shared/file-access'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { canCancel, canSend, canSign, type Contract } from './contracts-api'

type Props = Readonly<{
  contract: Contract
  downloading: string | undefined
  /** AC-31.12: the downloads need the agreement permissions (`file-access.tsx`), the Actions column `contracts.manage`. */
  canDownload: boolean
  canManage: boolean
  onDownload: (document: Contract['unsignedDocument']) => void
  onSend: (contract: Contract) => void
  onSign: (contract: Contract) => void
  onCancel: (contract: Contract) => void
}>

export function ContractRow({ contract, downloading, canDownload, canManage, onDownload, onSend, onSign, onCancel }: Props) {
  const { unsignedDocument, signedDocument } = contract
  return (
    <TableRow>
      <TableCell className="font-medium whitespace-normal break-words">{contract.title}</TableCell>
      <TableCell>
        <StatusBadge kind="contract" status={contract.status} />
      </TableCell>
      <TableCell className="whitespace-normal tabular-nums">{contract.sentAt ? formatDateTime(contract.sentAt) : <EmptyCell />}</TableCell>
      <TableCell className="whitespace-normal tabular-nums">{contract.signedAt ? formatDateTime(contract.signedAt) : <EmptyCell />}</TableCell>
      <TableCell>
        {canDownload ? (
          <div className="flex flex-col items-start gap-1">
            <Button
              variant="ghost"
              size="sm"
              disabled={downloading === unsignedDocument.id}
              aria-label={`Download unsigned PDF of ${contract.title}`}
              onClick={() => onDownload(unsignedDocument)}
            >
              <Download className="size-4" />
              Unsigned PDF
            </Button>
            {signedDocument && (
              <Button
                variant="ghost"
                size="sm"
                disabled={downloading === signedDocument.id}
                aria-label={`Download signed PDF of ${contract.title}`}
                onClick={() => onDownload(signedDocument)}
              >
                <Download className="size-4" />
                Signed PDF
              </Button>
            )}
          </div>
        ) : (
          <NoAccessLabel />
        )}
      </TableCell>
      {canManage && (
        <TableCell>
          <div className="flex flex-col items-start gap-1">
            {canSend(contract.status) && (
              <Button variant="ghost" size="sm" aria-label={`Send ${contract.title}`} onClick={() => onSend(contract)}>
                Send
              </Button>
            )}
            {canSign(contract.status) && (
              <Button variant="ghost" size="sm" aria-label={`Upload signed ${contract.title}`} onClick={() => onSign(contract)}>
                Upload signed
              </Button>
            )}
            {canCancel(contract.status) && (
              <Button variant="ghost" size="sm" aria-label={`Cancel ${contract.title}`} onClick={() => onCancel(contract)}>
                Cancel
              </Button>
            )}
          </div>
        </TableCell>
      )}
    </TableRow>
  )
}
