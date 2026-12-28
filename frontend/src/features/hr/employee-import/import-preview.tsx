import { useNavigate } from '@tanstack/react-router'
import { useState, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import type { ImportPreview as Preview } from './employee-import-api'
import { focusOnMount } from './focus'
import { ImportRowsTable } from './import-rows-table'
import { columnLabels, ignoredText, people, summaryText } from './preview-format'
import { PreviewMessages } from './preview-messages'
import type { EmployeeImport } from './use-employee-import'

function Fact({ label, children }: Readonly<{ label: string; children: ReactNode }>) {
  return (
    <div className="border-t border-divider py-2.5 first:border-t-0">
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="mt-0.5 text-foreground">{children}</dd>
    </div>
  )
}

function Facts({ preview }: Readonly<{ preview: Preview }>) {
  const filled = preview.personalColumns.map(({ column, rows }) => `${columnLabels[column]} (${Number(rows)})`).join(', ')
  const sites = preview.newSites.map((site) => `${site.name} (${people(site.people)})`).join(', ')
  return (
    <dl className="-my-2.5 text-sm">
      <Fact label="To import">{summaryText(preview)}</Fact>
      {sites && <Fact label="New sites">{`${sites}, created without an address`}</Fact>}
      {filled && <Fact label="Also imported">{`${filled}. The details are not shown here.`}</Fact>}
      {preview.ignoredColumns.length > 0 && <Fact label="Not imported">{ignoredText(preview.ignoredColumns)}</Fact>}
    </dl>
  )
}

/** The confirmation is the preview itself: no dialog. */
function Confirm({ flow, toImport }: Readonly<{ flow: EmployeeImport; toImport: number | string }>) {
  const navigate = useNavigate()
  const busy = flow.importing || flow.checking
  return (
    <Card>
      <CardHeader title="What happens when you import" />
      <CardContent className="flex flex-col gap-4">
        <ul className="list-disc space-y-1.5 pl-5 text-sm text-body">
          <li>They become active employees at once. Nobody is emailed.</li>
          <li>Without a site start date, a site assignment starts today.</li>
          <li>No agreement and no H&amp;S acknowledgement is recorded for them.</li>
          <li>An import cannot be undone in one step.</li>
        </ul>
        <div className="flex flex-wrap items-center gap-2">
          <Button type="button" disabled={busy} onClick={flow.run}>{`Import ${people(toImport)}`}</Button>
          <Button type="button" variant="secondary" disabled={busy} onClick={() => void navigate({ to: '/app/employees' })}>
            Cancel
          </Button>
          <p role="status" className="text-[13px] text-muted-foreground">
            {flow.importing ? 'Importing…' : ''}
          </p>
        </div>
      </CardContent>
    </Card>
  )
}

/** Step 2: what the import would do, row by row. Nothing is saved yet. */
export function ImportPreview({ flow, preview }: Readonly<{ flow: EmployeeImport; preview: Preview }>) {
  // Decided once: a message that appears later takes the focus itself, and the title must not take it back.
  const [focusTitle] = useState(() => !flow.notice && Number(preview.withErrors) === 0)
  // Not offered after a lost connection: check first what was saved.
  const offered = Number(preview.withErrors) === 0 && Number(preview.toImport) > 0 && flow.notice?.kind !== 'lost' && flow.notice?.kind !== 'unchecked'
  return (
    <>
      <PreviewMessages flow={flow} preview={preview} />
      {flow.checking && <p role="status" className="text-[13px] text-muted-foreground">Checking the file… Nothing is saved.</p>}
      <Card>
        <CardHeader
          title={
            <span ref={focusTitle ? focusOnMount : undefined} tabIndex={-1}>
              {flow.fileName}
            </span>
          }
          actions={
            <Button type="button" variant="ghost" size="sm" disabled={flow.importing} onClick={flow.startOver}>
              Choose another file
            </Button>
          }
        />
        <CardContent>
          <Facts preview={preview} />
        </CardContent>
      </Card>
      {offered && <Confirm flow={flow} toImport={preview.toImport} />}
      <ImportRowsTable preview={preview} />
    </>
  )
}
