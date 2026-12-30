import { some } from './bulk-counts'
import { PeopleList } from './people-list'
import type { BulkResult } from './bulk-actions-api'
import { outcomeText, type ActionTexts } from './bulk-texts'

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
      <PeopleList heading={`${some(out.length)} ${verb} ${state}`} rows={out} />
      <PeopleList heading={`Show the ${some(ok.length)}`} rows={ok} />
    </>
  )
}
