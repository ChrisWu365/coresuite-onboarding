import { Button } from './button'

type Props = Readonly<{
  page: number
  pageSize: number
  total: number
  onPage: (page: number) => void
  /** The rows belong to an earlier request, so their range is not named and paging waits. */
  loading?: boolean
  disabled?: boolean
  /** No Previous / Next when everything fits on one page. */
  hideSinglePage?: boolean
}>

/** "Showing a–b of N" with Previous and Next, under a table. */
export function Pager({ page, pageSize, total, onPage, loading = false, disabled = false, hideSinglePage = false }: Props) {
  const from = (page - 1) * pageSize + 1
  const to = Math.min(page * pageSize, total)
  const blocked = loading || disabled
  // `aria-disabled`, never `disabled`: the browser takes the focus from a button that becomes disabled under it.
  const step = (to: number, unavailable: boolean) => ({
    variant: 'secondary' as const,
    size: 'sm' as const,
    className: 'aria-disabled:cursor-default aria-disabled:opacity-50 aria-disabled:hover:bg-surface',
    'aria-disabled': blocked || unavailable,
    onClick: () => {
      if (!blocked && !unavailable) onPage(to)
    },
  })
  return (
    <div className="flex flex-wrap items-center justify-between gap-3 border-t border-border px-5 py-3 text-[13px] text-body">
      <span role="status" className="tabular-nums">{loading ? 'Loading…' : `Showing ${from}–${to} of ${total}`}</span>
      {!(hideSinglePage && total <= pageSize) && (
        <div className="flex gap-2">
          <Button {...step(page - 1, page <= 1)}>Previous</Button>
          <Button {...step(page + 1, to >= total)}>Next</Button>
        </div>
      )}
    </div>
  )
}
