import { useQuery } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { LoadError } from '@/features/hr/shared/load-error'
import { useDocumentDownload } from '@/features/hr/shared/use-document-download'
import { CancelContractDialog } from './cancel-contract-dialog'
import { ContractRow } from './contract-row'
import { contractsKey, listContracts, type Contract } from './contracts-api'
import { SendContractDialog } from './send-contract-dialog'
import { SignContractDialog } from './sign-contract-dialog'
import { UploadContractDialog } from './upload-contract-dialog'

/** The employee's contracts, newest first as the API returns them. */
export function EmployeeContracts({ employeeId }: Readonly<{ employeeId: string }>) {
  const [uploading, setUploading] = useState(false)
  const [sending, setSending] = useState<Contract>()
  const [signing, setSigning] = useState<Contract>()
  const [cancelling, setCancelling] = useState<Contract>()
  const contracts = useQuery({ queryKey: contractsKey(employeeId), queryFn: () => listContracts(employeeId) })
  const { downloading, error, download } = useDocumentDownload()

  return (
    <section aria-labelledby="contracts-heading" className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <div className="flex items-center gap-3">
        <h2 id="contracts-heading" className="text-sm font-semibold">
          Contracts
        </h2>
        <Button size="sm" className="ml-auto" onClick={() => setUploading(true)}>
          <Plus className="size-4" />
          Upload contract
        </Button>
      </div>
      {contracts.isPending && <p className="text-sm text-slate-600">Loading contracts…</p>}
      {contracts.isError && !contracts.data && (
        <LoadError variant="inline" message="Could not load the contracts." onRetry={() => void contracts.refetch()} />
      )}
      {contracts.data?.length === 0 && <p className="text-sm text-slate-600">No contracts yet.</p>}
      {contracts.data && contracts.data.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Title</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Sent</TableHead>
              <TableHead>Signed</TableHead>
              <TableHead>Download</TableHead>
              <TableHead>
                <span className="sr-only">Actions</span>
              </TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {contracts.data.map((contract) => (
              <ContractRow key={contract.id} contract={contract} downloading={downloading} onDownload={(d) => void download(d)} onSend={setSending} onSign={setSigning} onCancel={setCancelling} />
            ))}
          </TableBody>
        </Table>
      )}
      {error && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
      {uploading && <UploadContractDialog employeeId={employeeId} onClose={() => setUploading(false)} />}
      {sending && <SendContractDialog contract={sending} onClose={() => setSending(undefined)} />}
      {signing && <SignContractDialog contract={signing} onClose={() => setSigning(undefined)} />}
      {cancelling && <CancelContractDialog contract={cancelling} onClose={() => setCancelling(undefined)} />}
    </section>
  )
}
