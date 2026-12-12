import { Download } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { TableCell, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { canCancel, canSend, canSign, type Contract } from './contracts-api'

type Props = Readonly<{
  contract: Contract
  downloading: string | undefined
  onDownload: (document: Contract['unsignedDocument']) => void
  onSend: (contract: Contract) => void
  onSign: (contract: Contract) => void
  onCancel: (contract: Contract) => void
}>

export function ContractRow({ contract, downloading, onDownload, onSend, onSign, onCancel }: Props) {
  const { unsignedDocument, signedDocument } = contract
  return (
    <TableRow>
      <TableCell className="font-medium">{contract.title}</TableCell>
      <TableCell>
        <StatusBadge kind="contract" status={contract.status} />
      </TableCell>
      <TableCell>{contract.sentAt ? formatDateTime(contract.sentAt) : <EmptyCell />}</TableCell>
      <TableCell>{contract.signedAt ? formatDateTime(contract.signedAt) : <EmptyCell />}</TableCell>
      <TableCell>
        <div className="flex gap-2">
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
      </TableCell>
      <TableCell>
        <div className="flex gap-2">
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
    </TableRow>
  )
}
