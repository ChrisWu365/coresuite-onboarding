import { Card, CardContent, CardHeader } from '@/components/ui/card'
import type { EmailTemplatePreview } from './email-templates-api'

/** The preview card: it asks for a click on Preview, then shows the server-rendered draft (subject when the template has one, and the body inside the layout). */
export function TemplatePreview({ preview }: Readonly<{ preview: EmailTemplatePreview | undefined }>) {
  return (
    <Card aria-label="Preview">
      <CardHeader title="Preview" actions={<span className="text-[13px] text-muted-foreground">Sample data · nothing is sent</span>} />
      <CardContent className="flex flex-col gap-3">
        {!preview && <p className="text-sm text-muted-foreground">Click Preview to see how this email reads with sample data.</p>}
        {preview && preview.subject !== null && (
          <div>
            <div className="text-xs text-muted-foreground">Subject</div>
            <div className="font-semibold text-foreground">{preview.subject}</div>
          </div>
        )}
        {preview && <pre className="rounded-control border border-divider bg-subtle p-4 font-sans text-sm whitespace-pre-wrap text-foreground">{preview.body}</pre>}
      </CardContent>
    </Card>
  )
}
