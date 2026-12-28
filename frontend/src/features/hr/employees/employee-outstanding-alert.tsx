import { Alert } from '@/components/ui/alert'

// Structural types: the route passes rows from the contracts and H&S features, which this feature never imports.
type HsRow = Readonly<{ title: string; version: number | string; status: string; isSuperseded: boolean }>
type ContractRow = Readonly<{ title: string; status: string }>

export type OutstandingItem = Readonly<{ kind: 'hs' | 'contract'; title: string }>

/** AC-22.6: an H&S acknowledgement that is Pending and not superseded, or a contract that was sent and is not signed yet. */
export function outstandingItems(hsRows: readonly HsRow[], contracts: readonly ContractRow[]): OutstandingItem[] {
  return [
    ...hsRows.filter((row) => row.status === 'Pending' && !row.isSuperseded).map((row): OutstandingItem => ({ kind: 'hs', title: `${row.title} v${row.version}` })),
    ...contracts.filter((contract) => contract.status === 'Sent').map((contract): OutstandingItem => ({ kind: 'contract', title: contract.title })),
  ]
}

const plural = (count: number, one: string, many: string) => `${count} ${count === 1 ? one : many}`

/** One item names itself; several are counted ("2 H&S documents and 1 contract are waiting"). */
export function outstandingTitle(items: readonly OutstandingItem[]): string {
  if (items.length === 1) {
    const [item] = items
    return item!.kind === 'hs' ? `${item!.title} is waiting for acknowledgement` : `${item!.title} is waiting for signature`
  }
  const hs = items.filter((item) => item.kind === 'hs').length
  const contracts = items.length - hs
  const parts = [hs > 0 && plural(hs, 'H&S document', 'H&S documents'), contracts > 0 && plural(contracts, 'contract', 'contracts')].filter(Boolean)
  return `${parts.join(' and ')} are waiting`
}

type Props = Readonly<{
  hsRows: readonly HsRow[]
  contracts: readonly ContractRow[]
}>

/** AC-47.22: the H&S link actions are in the H&S documents card only; the alert leads there and moves focus to it. */
function HsCardLink() {
  return (
    <a
      href="#hs-card"
      className="text-sm font-semibold text-accent hover:underline"
      onClick={(event) => {
        event.preventDefault()
        const card = document.getElementById('hs-card')
        card?.focus()
        card?.scrollIntoView?.({ block: 'start' })
      }}
    >
      Go to H&amp;S documents
    </a>
  )
}

/** A warning under the header while something is waiting on the employee; nothing when nothing is. */
export function EmployeeOutstandingAlert({ hsRows, contracts }: Props) {
  const items = outstandingItems(hsRows, contracts)
  if (items.length === 0) return null
  return (
    <Alert
      tone="warning"
      aria-label="Outstanding"
      title={outstandingTitle(items)}
      action={items.some((item) => item.kind === 'hs') ? <HsCardLink /> : undefined}
    >
      {items.length > 1 ? items.map((item) => item.title).join(', ') : undefined}
    </Alert>
  )
}
