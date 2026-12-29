import { Download } from 'lucide-react'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'

type Props = Readonly<{ running: boolean; onExport: () => void }>

/** AC-51.22: what the file holds, how to keep it, and the start. */
export function ExportContentsCard({ running, onExport }: Props) {
  return (
    <Card>
      <CardHeader title="All data and files of your company" />
      <CardContent className="flex flex-col gap-4 text-sm text-body">
        <p>
          One ZIP file: employees, candidates, agreements, H&amp;S records, sites, templates, emails, members and the history, as CSV
          for spreadsheets and as JSON for other systems, and every uploaded or signed file. A README explains it.
        </p>
        <Alert tone="warning" title="The file can be read by anyone who has it">
          It holds bank accounts, IRD numbers, health answers, pay rates and personal documents. Save it only where it is protected,
          and delete copies you no longer need.
        </Alert>
        <div>
          <p className="mb-1.5 font-semibold text-foreground">Good to know</p>
          <ul className="flex list-disc flex-col gap-1 pl-5">
            <li>Your company must keep its employment records itself. Some must be kept for 6 or 7 years; the README lists what we found. It is not legal advice.</li>
            <li>CoreSuite keeps no copy of the file. If the download breaks off, start a new one.</li>
            <li>We email every owner when an export starts.</li>
          </ul>
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Button disabled={running} onClick={onExport}>
            <Download className="size-4" />
            Export data
          </Button>
          {running && <span className="text-xs text-muted-foreground">An export is running.</span>}
        </div>
      </CardContent>
    </Card>
  )
}
