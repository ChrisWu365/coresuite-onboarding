export type PersonRow = Readonly<{ id: string; name: string; why: string }>

/** One group of the people of a bulk action, closed until it is opened; nothing when nobody is in it. */
export function PeopleList({ heading, rows }: Readonly<{ heading: string; rows: PersonRow[] }>) {
  if (rows.length === 0) return null
  return (
    <details className="rounded-control border border-border">
      <summary className="cursor-pointer px-3 py-2.5 font-semibold text-foreground">{heading}</summary>
      <ul className="max-h-44 overflow-y-auto px-3 pb-2">
        {rows.map((row) => (
          <li key={row.id} className="flex justify-between gap-3 border-t border-border py-1.5">
            <span className="text-foreground">{row.name}</span>
            <span className="text-muted-foreground">{row.why}</span>
          </li>
        ))}
      </ul>
    </details>
  )
}
