import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { FileInput } from '@/components/ui/file-input'
import { SampleDownload } from '@/features/hr/shared/sample-download'
import { focusOnMount } from './focus'
import type { EmployeeImport } from './use-employee-import'

function BeforeYouStart() {
  return (
    <Card>
      <CardHeader title="Before you start" />
      <CardContent className="flex flex-col gap-3 text-sm text-body">
        <ul className="list-disc space-y-1.5 pl-5">
          <li>
            For people who <strong>already work</strong> for the company. Invite new hires as candidates, so that they sign the agreement
            and do the H&amp;S induction.
          </li>
          <li>Each person needs their own email address.</li>
          <li>People who are already in CoreSuite are skipped, never changed.</li>
          <li>Nothing is saved before you confirm, and the file itself is not kept.</li>
        </ul>
        <SampleDownload kind="employee-import" />
      </CardContent>
    </Card>
  )
}

/** The callback ref of the box around the file field. Outside the component, so that it runs when it appears only. */
const focusField = (box: HTMLElement | null) => box?.querySelector('input')?.focus()

/** Step 1: the template and the upload; the file is checked as soon as it is chosen. */
export function ChooseFile({ flow }: Readonly<{ flow: EmployeeImport }>) {
  return (
    <div className="grid items-start gap-5 lg:grid-cols-2">
      <BeforeYouStart />
      <Card>
        <CardHeader
          title={
            <span ref={flow.startedOver ? focusOnMount : undefined} tabIndex={-1}>
              Upload
            </span>
          }
        />
        <CardContent className="flex flex-col items-start gap-4">
          <div ref={flow.dropped ? focusField : undefined} className="w-full">
            <FileInput
              data-outcome={flow.dropped || undefined}
              label="Spreadsheet"
              hint="Excel file (.xlsx), up to 2 MB and 500 people"
              accept=".xlsx"
              error={flow.fileError}
              onChange={(event) => {
                const picked = event.target.files?.[0]
                // Emptied, so that the corrected file fires `change` also under the same path, which Chromium would
                // otherwise take for no change. The field keeps showing the name, the focus and the error.
                event.target.value = ''
                void flow.choose(picked)
              }}
            />
          </div>
          <p role="status" className="text-[13px] text-muted-foreground empty:hidden">
            {flow.checking ? 'Checking the file… Nothing is saved.' : ''}
          </p>
          {flow.canRetry && flow.checkAgain && (
            <Button type="button" variant="secondary" size="sm" onClick={flow.checkAgain}>
              Check again
            </Button>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
