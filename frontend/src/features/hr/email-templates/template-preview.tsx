import type { EmailTemplatePreview } from './email-templates-api'

/** The server-rendered draft: subject (when the template has one) and body inside the default layout. */
export function TemplatePreview({ preview }: Readonly<{ preview: EmailTemplatePreview }>) {
  return (
    <section aria-label="Preview" className="flex flex-col gap-2 rounded-lg border border-slate-200/80 bg-white p-4 shadow-xs">
      <h2 className="text-sm font-semibold">Preview</h2>
      <p className="text-xs text-slate-500">Rendered with sample data. Nothing is saved or sent.</p>
      {preview.subject !== null && <p className="text-sm font-medium">{preview.subject}</p>}
      <pre className="font-sans text-sm whitespace-pre-wrap">{preview.body}</pre>
    </section>
  )
}
