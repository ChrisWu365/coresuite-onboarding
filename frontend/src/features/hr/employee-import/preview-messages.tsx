import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { focusOnMount } from './focus'
import type { ImportPreview } from './employee-import-api'
import type { EmployeeImport, Notice } from './use-employee-import'

const alerts = {
  changed: ['warning', 'The result has changed', 'Something has changed in CoreSuite since you checked this file, so nothing was imported. Check the result below again.'],
  lost: ['danger', 'We could not confirm the import', 'The connection was lost. Check the file again to see what was saved: people who were imported then show as already in CoreSuite.'],
  busy: ['danger', 'CoreSuite is busy and nothing was imported. Try again.', undefined],
  unchecked: ['danger', 'The result has changed, and the file could not be checked again', 'Nothing was imported. Check the file again before you import it.'],
} as const

/** A check answered with 503. After a lost import it stays unknown what was saved. */
const serverBusy = {
  lost: ['danger', 'CoreSuite is busy and the file could not be checked', 'We still do not know whether the import was saved. Check the file again in a moment.'],
  unchecked: ['danger', 'CoreSuite is busy and the changed result could not be checked', 'Nothing was imported. Check the file again in a moment.'],
} as const

function alertOf(notice: Notice) {
  if (notice.kind === 'refused') return ['danger', 'Nothing was imported', notice.message] as const
  if ((notice.kind === 'lost' || notice.kind === 'unchecked') && notice.serverBusy) return serverBusy[notice.kind]
  return alerts[notice.kind]
}

/** What happened to the last attempt. It takes the focus when it appears. */
function NoticeAlert({ notice, onCheckAgain }: Readonly<{ notice: Notice; onCheckAgain: (() => void) | undefined }>) {
  const [tone, title, text] = alertOf(notice)
  const action = (notice.kind === 'lost' || notice.kind === 'unchecked') && (
    <Button type="button" variant="secondary" size="sm" onClick={onCheckAgain}>
      Check again
    </Button>
  )
  return (
    <Alert ref={focusOnMount} tabIndex={-1} data-outcome tone={tone} title={title} action={action || undefined}>
      {text}
    </Alert>
  )
}

/** The messages above the preview: the last attempt first, then what stops the import. */
export function PreviewMessages({ flow, preview }: Readonly<{ flow: EmployeeImport; preview: ImportPreview }>) {
  const toFix = Number(preview.withErrors)
  return (
    <>
      {flow.notice && <NoticeAlert notice={flow.notice} onCheckAgain={flow.checkAgain} />}
      {toFix > 0 && (
        <Alert
          ref={flow.notice ? undefined : focusOnMount}
          tabIndex={-1}
          tone="danger"
          title={`${toFix} ${toFix === 1 ? 'row needs' : 'rows need'} fixing before you can import`}
          action={
            <Button type="button" variant="secondary" size="sm" onClick={flow.startOver}>
              Upload corrected file
            </Button>
          }
        >
          Correct them in your spreadsheet and upload it again. Nothing has been imported.
        </Alert>
      )}
      {toFix === 0 && Number(preview.toImport) === 0 && (
        <Alert tone="info" title="There is nobody to import">
          Everyone in this file is already in CoreSuite or has left the company.
        </Alert>
      )}
    </>
  )
}
