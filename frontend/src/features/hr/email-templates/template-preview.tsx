import { Eye } from 'lucide-react'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { SampleDataChip } from '@/features/hr/shared/context-chips'
import type { EmailTemplatePreview } from './email-templates-api'

/** The preview card: empty until Preview is clicked, then it shows the server-rendered draft (subject when the template has one, and the body inside the layout). */
export function TemplatePreview({ preview }: Readonly<{ preview: EmailTemplatePreview | undefined }>) {
  return (
    <Card aria-label="Preview">
      <CardHeader title="Preview" actions={<SampleDataChip />} />
      <CardContent className="flex flex-col gap-3">
        {!preview && <EmptyState icon={Eye} title="No preview yet" />}
        {preview && preview.subject !== null && (
          <div>
            <div className="text-xs text-muted-foreground">Subject</div>
            <div className="font-semibold text-foreground">{preview.subject}</div>
          </div>
        )}
        {preview && <pre className="rounded-control border border-dashed border-border bg-subtle p-4 font-sans text-sm whitespace-pre-wrap text-foreground">{preview.body}</pre>}
      </CardContent>
    </Card>
  )
}
