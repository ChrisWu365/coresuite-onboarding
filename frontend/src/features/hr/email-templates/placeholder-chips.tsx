import type { EmailTemplate } from './email-templates-api'

/** The placeholders the subject and body may use; the required ones are marked. */
export function PlaceholderChips({ template }: Readonly<{ template: EmailTemplate }>) {
  return (
    <div className="flex flex-col gap-1.5">
      <p className="text-xs font-medium text-slate-500">Placeholders</p>
      <ul className="flex flex-wrap gap-2">
        {template.allowedPlaceholders.map((name) => {
          const required = template.requiredPlaceholders.includes(name)
          return (
            <li
              key={name}
              className="rounded-full border border-slate-200 bg-slate-100 px-2.5 py-0.5 font-mono text-xs text-slate-700"
            >
              {`{{${name}}}`}
              {required && <span className="ml-1 font-sans text-rose-700">required</span>}
            </li>
          )
        })}
      </ul>
    </div>
  )
}
