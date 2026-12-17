import { useQuery } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Table, TableBody, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { LoadError } from '@/components/ui/load-error'
import { useCanDownload } from '@/features/hr/shared/file-access'
import { useDocumentDownload } from '@/features/hr/shared/use-document-download'
import { CancelContractDialog } from './cancel-contract-dialog'
import { ContractRow } from './contract-row'
import { contractsKey, listContracts, type Contract } from './contracts-api'
import { SendContractDialog } from './send-contract-dialog'
import { SignContractDialog } from './sign-contract-dialog'
import { UploadContractDialog } from './upload-contract-dialog'

/** The employee's contracts. The card and the page's outstanding alert read them through this one query (same key, one request). */
export function useEmployeeContracts(employeeId: string, enabled = true) {
  return useQuery({ queryKey: contractsKey(employeeId), queryFn: () => listContracts(employeeId), enabled })
}

/** The employee's contracts, newest first as the API returns them. */
export function EmployeeContracts({ employeeId }: Readonly<{ employeeId: string }>) {
  const [uploading, setUploading] = useState(false)
  const [sending, setSending] = useState<Contract>()
  const [signing, setSigning] = useState<Contract>()
  const [cancelling, setCancelling] = useState<Contract>()
  const contracts = useEmployeeContracts(employeeId)
  const { downloading, error, download } = useDocumentDownload()
  const canManage = useCan('contracts.manage')
  const canDownload = useCanDownload('agreement')

  return (
    <Card aria-label="Contracts">
      <CardHeader
        title="Contracts"
        actions={
          canManage && (
            <Button variant="secondary" size="sm" onClick={() => setUploading(true)}>
              <Plus className="size-4" />
              Upload contract
            </Button>
          )
        }
      />
      {contracts.isPending && <CardContent className="text-sm text-muted-foreground">Loading contracts…</CardContent>}
      {contracts.isError && !contracts.data && (
        <CardContent>
        <LoadError variant="inline" message="Could not load the contracts." onRetry={() => void contracts.refetch()} />
        </CardContent>
      )}
      {contracts.data?.length === 0 && <EmptyState title="No contracts yet." />}
      {contracts.data && contracts.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Title</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Sent</TableHead>
              <TableHead>Signed</TableHead>
              <TableHead>Download</TableHead>
              {canManage && (
                <TableHead>
                  <span className="sr-only">Actions</span>
                </TableHead>
              )}
            </TableRow>
          </TableHeader>
          <TableBody>
            {contracts.data.map((contract) => (
              <ContractRow key={contract.id} contract={contract} downloading={downloading} canDownload={canDownload} canManage={canManage} onDownload={(d) => void download(d)} onSend={setSending} onSign={setSigning} onCancel={setCancelling} />
            ))}
          </TableBody>
        </Table>
      )}
      {error && (
        <CardContent>
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        </CardContent>
      )}
      {uploading && <UploadContractDialog employeeId={employeeId} onClose={() => setUploading(false)} />}
      {sending && <SendContractDialog contract={sending} onClose={() => setSending(undefined)} />}
      {signing && <SignContractDialog contract={signing} onClose={() => setSigning(undefined)} />}
      {cancelling && <CancelContractDialog contract={cancelling} onClose={() => setCancelling(undefined)} />}
    </Card>
  )
}
