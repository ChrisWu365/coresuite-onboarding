import { useQuery } from '@tanstack/react-query'
import { Building2, Plus } from 'lucide-react'
import { useCallback, useMemo, useState } from 'react'
import { listSites, siteListKey, type Site } from '@/api/sites-list-api'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'
import { LoadError } from '@/components/ui/load-error'
import { SiteFormSheet } from './site-form-sheet'
import { SitesTable } from './sites-table'
import { Loading } from '@/components/ui/loading'
import { useSearchText } from '@/features/hr/shared/use-search-text'

const noSites: Site[] = []

type Props = Readonly<{
  /** "Show inactive", from the URL. */
  showInactive: boolean
  onShowInactiveChange: (showInactive: boolean) => void
}>

export function SitesPage({ showInactive, onShowInactiveChange }: Props) {
  const search = useSearchText()
  // `site` is kept while the sheet closes so its title does not flip during the exit animation.
  const [sheet, setSheet] = useState<{ open: boolean; site?: Site }>({ open: false })

  const sites = useQuery({
    queryKey: siteListKey(showInactive),
    queryFn: () => listSites(showInactive),
  })
  const canManage = useCan('sites.manage')

  const all = sites.data ?? noSites
  const visible = useMemo(() => {
    const term = search.text.trim().toLowerCase()
    if (!term) return all
    return all.filter((site) => `${site.name}\n${site.address}`.toLowerCase().includes(term))
  }, [all, search.text])

  const openCreate = useCallback(() => setSheet({ open: true }), [])
  const openEdit = useCallback((site: Site) => setSheet({ open: true, site }), [])

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Sites"
        meta={sites.data && <span className="text-heading text-muted-foreground tabular-nums">{visible.length}<span className="sr-only"> {visible.length === 1 ? 'site' : 'sites'}</span></span>}
        actions={
          canManage && (
            <Button onClick={openCreate}>
              <Plus className="size-4" />
              New site
            </Button>
          )
        }
      />

      <Card>
        <div className="flex flex-wrap items-center gap-x-4 gap-y-2 border-b border-border px-5 py-3">
          <Input
            type="search"
            aria-label="Search sites"
            placeholder="Search by name or address"
            className="max-w-xs"
            {...search.inputProps}
          />
          <div className="ml-auto flex items-center gap-2">
            <Switch id="show-inactive" checked={showInactive} onCheckedChange={onShowInactiveChange} />
            <Label htmlFor="show-inactive">Show inactive</Label>
          </div>
        </div>

        <SitesContent
          loading={sites.isPending}
          failed={sites.isError}
          onRetry={() => void sites.refetch()}
          total={all.length}
          visible={visible}
          showInactive={showInactive}
          onCreate={canManage ? openCreate : undefined}
          onEdit={canManage ? openEdit : undefined}
        />
      </Card>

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
  /** Both actions are undefined for a member without `sites.manage` (AC-31.15). */
  onCreate: (() => void) | undefined
  onEdit: ((site: Site) => void) | undefined
}>

const messageClass = 'p-12 text-center text-sm text-muted-foreground'

function SitesContent({ loading, failed, onRetry, total, visible, showInactive, onCreate, onEdit }: ContentProps) {
  if (loading) return <Loading>Loading sites…</Loading>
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
      <EmptyState
        icon={Building2}
        title={showInactive ? 'No sites yet' : 'No active sites'}
        description={
          showInactive
            ? 'Sites are the workplaces employees are assigned to.' + (onCreate ? ' Add the first one to get started.' : '')
            : (onCreate ? 'Add a site, or turn on "Show inactive"' : 'Turn on "Show inactive"') + ' to see deactivated ones.'
        }
        action={
          onCreate && (
            <Button onClick={onCreate}>
              <Plus className="size-4" />
              Add a site
            </Button>
          )
        }
      />
    )
  }
  if (visible.length === 0) return <p className={messageClass}>No sites match your search.</p>
  return <SitesTable sites={visible} onEdit={onEdit} />
}
