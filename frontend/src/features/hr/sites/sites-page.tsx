import { useQuery } from '@tanstack/react-query'
import { Building2, Plus } from 'lucide-react'
import { useCallback, useMemo, useState } from 'react'
import { listSites, siteListKey, type Site } from '@/api/sites-list-api'
import { HeaderAction } from '@/components/layout/app-shell'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'
import { LoadError } from '@/features/hr/shared/load-error'
import { DeactivateSiteDialog } from './deactivate-site-dialog'
import { SiteFormSheet } from './site-form-sheet'
import { SitesTable } from './sites-table'
import { useSiteActive } from './use-site-active'

const noSites: Site[] = []

export function SitesPage() {
  const [showInactive, setShowInactive] = useState(false)
  const [search, setSearch] = useState('')
  // `site` is kept while the sheet closes so its title does not flip during the exit animation.
  const [sheet, setSheet] = useState<{ open: boolean; site?: Site }>({ open: false })

  const sites = useQuery({
    queryKey: siteListKey(showInactive),
    queryFn: () => listSites(showInactive),
  })
  const active = useSiteActive()

  const all = sites.data ?? noSites
  const visible = useMemo(() => {
    const term = search.trim().toLowerCase()
    if (!term) return all
    return all.filter((site) => `${site.name}\n${site.address}`.toLowerCase().includes(term))
  }, [all, search])

  const openCreate = useCallback(() => setSheet({ open: true }), [])
  const openEdit = useCallback((site: Site) => setSheet({ open: true, site }), [])

  return (
    <div className="flex flex-col gap-6">
      <HeaderAction>
        <Button onClick={openCreate}>
          <Plus className="size-4" />
          New site
        </Button>
      </HeaderAction>

      <h1 className="text-lg font-semibold">Sites</h1>

      <section className="rounded-lg border border-slate-200/80 bg-white shadow-xs">
        <div className="flex items-center gap-4 border-b border-slate-200/80 p-3">
          <Input
            type="search"
            aria-label="Search sites"
            placeholder="Search by name or address"
            className="max-w-xs"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
          <div className="ml-auto flex items-center gap-2">
            <Switch id="show-inactive" checked={showInactive} onCheckedChange={setShowInactive} />
            <Label htmlFor="show-inactive">Show inactive</Label>
          </div>
        </div>

        {active.failed && (
          <p role="alert" className="border-b border-slate-200/80 px-4 py-2 text-sm text-rose-700">
            Could not change the site status. Please try again.
          </p>
        )}

        <SitesContent
          loading={sites.isPending}
          failed={sites.isError}
          onRetry={() => void sites.refetch()}
          total={all.length}
          visible={visible}
          showInactive={showInactive}
          busy={active.pending}
          onCreate={openCreate}
          onEdit={openEdit}
          onSetActive={active.setActive}
        />
      </section>

      {active.confirmation && (
        <DeactivateSiteDialog
          siteName={active.confirmation.site.name}
          count={active.confirmation.count}
          pending={active.pending}
          onConfirm={active.confirm}
          onCancel={active.cancel}
        />
      )}

      <SiteFormSheet open={sheet.open} site={sheet.site} onClose={() => setSheet((s) => ({ ...s, open: false }))} />
    </div>
  )
}

type ContentProps = Readonly<{
  loading: boolean
  failed: boolean
  onRetry: () => void
  total: number
  visible: Site[]
  showInactive: boolean
  busy: boolean
  onCreate: () => void
  onEdit: (site: Site) => void
  onSetActive: (site: Site, isActive: boolean) => void
}>

const messageClass = 'p-12 text-center text-sm text-slate-600'

function SitesContent({ loading, failed, onRetry, total, visible, showInactive, busy, onCreate, onEdit, onSetActive }: ContentProps) {
  if (loading) return <p className={messageClass}>Loading sites…</p>
  if (failed) {
    return (
      <LoadError
        message="Could not load the sites. Reload the page to try again."
        onRetry={onRetry}
      />
    )
  }
  if (total === 0) {
    return (
      <div className="flex flex-col items-center gap-3 p-12 text-center">
        <Building2 className="size-5 text-slate-400" />
        <p className="text-sm font-medium">{showInactive ? 'No sites yet' : 'No active sites'}</p>
        <p className="max-w-sm text-sm text-slate-600">
          {showInactive
            ? 'Sites are the workplaces employees are assigned to. Add the first one to get started.'
            : 'Add a site, or turn on "Show inactive" to see deactivated ones.'}
        </p>
        <Button onClick={onCreate}>
          <Plus className="size-4" />
          Add a site
        </Button>
      </div>
    )
  }
  if (visible.length === 0) return <p className={messageClass}>No sites match your search.</p>
  return <SitesTable sites={visible} busy={busy} onEdit={onEdit} onSetActive={onSetActive} />
}
