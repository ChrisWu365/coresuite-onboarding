import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { PageHeader } from '@/components/layout/page-header'
import { ConfirmExportDialog } from './confirm-export-dialog'
import { createDataExport, dataExportsQueryKey, isActive, listDataExports, startDownload, type DataExport } from './data-export-api'
import { ExportBanner } from './export-banner'
import { ExportContentsCard } from './export-contents-card'
import { ExportHistory } from './export-history'

const pollMs = 3000

/** AC-51.22: the export of all data of the company. `embedded` in the page of a leaving company, which has its own title. */
export function DataExportPage({ embedded = false }: Readonly<{ embedded?: boolean }>) {
  const queryClient = useQueryClient()
  const list = useQuery({
    queryKey: dataExportsQueryKey,
    queryFn: listDataExports,
    refetchInterval: (query) => {
      const newest = query.state.data?.[0]
      return newest && isActive(newest) ? pollMs : false
    },
  })
  const [confirming, setConfirming] = useState(false)
  // The banner speaks about one export: one started here, or one seen running during this visit, and then how it ended.
  // An export that had ended before the page was opened is only a line in the list.
  const [followed, setFollowed] = useState<string>()
  const newest = list.data?.[0]
  if (newest && isActive(newest) && followed !== newest.id) setFollowed(newest.id)
  const shown = list.data?.find((entry) => entry.id === followed)

  async function confirm(code: string) {
    try {
      return await createDataExport(code)
    } finally {
      // Also after a refusal: "an export is running" means the list on screen is old.
      void queryClient.invalidateQueries({ queryKey: dataExportsQueryKey })
    }
  }

  async function started(entry: DataExport) {
    setConfirming(false)
    startDownload(entry.id)
    // An older list request still under way must not take the new entry away again.
    await queryClient.cancelQueries({ queryKey: dataExportsQueryKey })
    queryClient.setQueryData<DataExport[]>(dataExportsQueryKey, (old) => [entry, ...(old ?? []).filter((other) => other.id !== entry.id)])
    setFollowed(entry.id)
    void queryClient.invalidateQueries({ queryKey: dataExportsQueryKey })
  }

  return (
    <div className="flex flex-col gap-6">
      {!embedded && <PageHeader title="Export data" />}
      {shown && <ExportBanner entry={shown} />}
      <ExportContentsCard running={newest?.status === 'Running'} onExport={() => setConfirming(true)} />
      <ExportHistory exports={list.data} failed={list.isError} onRetry={() => void list.refetch()} />
      {confirming && <ConfirmExportDialog confirm={confirm} onClose={() => setConfirming(false)} onStarted={(entry) => void started(entry)} />}
    </div>
  )
}
