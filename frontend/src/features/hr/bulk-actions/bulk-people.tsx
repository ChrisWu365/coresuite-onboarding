import type { BulkResult } from './bulk-actions-api'
import { outcomeText, some, type ActionTexts } from './bulk-texts'

type Row = Readonly<{ id: string; name: string; why: string }>

function People({ heading, rows }: Readonly<{ heading: string; rows: Row[] }>) {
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

/** Who is left out and why, and who it applies to; the same lists for the check and the result (AC-53.7, 53.8). */
export function BulkPeople({ result, texts, done }: Readonly<{ result: BulkResult; texts: ActionTexts; done: boolean }>) {
  const rows = result.people.map((person) => ({
    id: person.employeeId,
    name: person.fullName ?? 'Unknown person',
    why: outcomeText(person.outcome, texts),
  }))
  const out = rows.filter((row) => row.why !== '')
  const ok = rows.filter((row) => row.why === '')
  const verb = out.length === 1 ? 'is' : 'are'
  const state = done ? 'unchanged' : 'left out'
  return (
    <>
      <People heading={`${some(out.length)} ${verb} ${state}`} rows={out} />
      <People heading={`Show the ${some(ok.length)}`} rows={ok} />
    </>
  )
}
