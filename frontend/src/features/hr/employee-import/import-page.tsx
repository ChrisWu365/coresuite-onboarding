import { Link } from '@tanstack/react-router'
import { cn } from 'cn'
import { PageHeader } from '@/components/layout/page-header'
import { useReportUnsaved, useUnsavedForm } from '@/components/unsaved/use-unsaved'
import { ChooseFile } from './choose-file'
import { ImportDone } from './import-done'
import { ImportPreview } from './import-preview'
import { useEmployeeImport, type EmployeeImport } from './use-employee-import'

const stepNames = ['Choose a file', 'Check', 'Done'] as const

function Steps({ current }: Readonly<{ current: number }>) {
  return (
    <ol aria-label="Steps" className="flex flex-wrap gap-x-6 gap-y-2">
      {stepNames.map((name, index) => (
        <li key={name} aria-current={index === current ? 'step' : undefined} className={cn('flex items-center gap-2 text-sm', index === current ? 'font-semibold text-foreground' : 'font-medium text-muted-foreground')}>
          <span
            aria-hidden="true"
            className={cn('flex size-6 items-center justify-center rounded-full border text-xs font-semibold', index <= current ? 'border-accent bg-accent text-on-accent' : 'border-border-strong bg-surface')}
          >
            {index + 1}
          </span>
          {name}
        </li>
      ))}
    </ol>
  )
}

function Step({ flow }: Readonly<{ flow: EmployeeImport }>) {
  if (flow.result) return <ImportDone result={flow.result} />
  if (flow.preview) return <ImportPreview key={flow.checks} flow={flow} preview={flow.preview} />
  return <ChooseFile flow={flow} />
}

/** Brings people who already work for the company in from a spreadsheet: choose, check, done. */
export function ImportPage() {
  const flow = useEmployeeImport()
  useReportUnsaved(useUnsavedForm(), flow.unsaved, flow.importing ? 'running' : 'discard')
  let current = flow.preview ? 1 : 0
  if (flow.result) current = 2
  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Import employees"
        breadcrumb={[
          <Link key="list" to="/app/employees" className="hover:underline">
            Employees
          </Link>,
          <span key="current">Import employees</span>,
        ]}
      />
      <Steps current={current} />
      <Step flow={flow} />
    </div>
  )
}
