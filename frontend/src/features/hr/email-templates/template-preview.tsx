import { Card, CardContent, CardHeader } from '@/components/ui/card'
import type { EmailTemplatePreview } from './email-templates-api'

/** The server-rendered draft: subject (when the template has one) and body inside the default layout. */
export function TemplatePreview({ preview }: Readonly<{ preview: EmailTemplatePreview }>) {
  return (
    <Card aria-label="Preview">
      <CardHeader title="Preview" />
      <CardContent className="flex flex-col gap-2">
        <p className="text-xs text-muted-foreground">Rendered with sample data. Nothing is saved or sent.</p>
        {preview.subject !== null && <p className="text-sm font-medium text-foreground">{preview.subject}</p>}
        <pre className="font-sans text-sm whitespace-pre-wrap text-body">{preview.body}</pre>
      </CardContent>
    </Card>
  )
}
