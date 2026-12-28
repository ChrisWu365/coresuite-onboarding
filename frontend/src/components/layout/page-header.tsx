import { Fragment, type ReactNode } from 'react'
import { usePageTitle } from './use-page-title'

type Props = Readonly<{
  title: ReactNode
  /** A count or status next to the title. */
  meta?: ReactNode
  /** Parent pages as links, then the current one as text; shown above the title on detail pages. */
  breadcrumb?: readonly ReactNode[]
  /** The page's actions, on the right. */
  actions?: ReactNode
}>

/** Parent pages as links, then the current page as text. Renders nothing for an empty list. */
export function Breadcrumb({ items }: Readonly<{ items?: readonly ReactNode[] }>) {
  if (!items || items.length === 0) return null
  return (
    <nav aria-label="Breadcrumb" className="flex items-center gap-1.5 text-[13px] text-muted-foreground">
      {items.map((crumb, index) => (
        <Fragment key={index}>
          {index > 0 && <span aria-hidden="true">/</span>}
          {crumb}
        </Fragment>
      ))}
    </nav>
  )
}

/** The one page title (`h1`) with its optional breadcrumb, meta and actions. A text title also names the browser tab. */
export function PageHeader({ title, meta, breadcrumb, actions }: Props) {
  usePageTitle(typeof title === 'string' ? title : undefined)
  return (
    <div className="flex flex-col gap-1.5">
      <Breadcrumb items={breadcrumb} />
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="text-title tracking-[-0.01em] text-foreground">{title}</h1>
        {meta}
        {actions && <div className="ml-auto flex flex-wrap gap-2">{actions}</div>}
      </div>
    </div>
  )
}
