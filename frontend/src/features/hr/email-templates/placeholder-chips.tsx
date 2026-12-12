import type { EmailTemplate } from './email-templates-api'

/** The placeholders the subject and body may use; the required ones are marked. */
export function PlaceholderChips({ template }: Readonly<{ template: EmailTemplate }>) {
  return (
    <div className="flex flex-col gap-1.5">
      <p className="text-[13px] font-medium text-foreground">Placeholders</p>
      <ul className="flex flex-wrap gap-2">
        {template.allowedPlaceholders.map((name) => {
          const required = template.requiredPlaceholders.includes(name)
          return (
            <li
              key={name}
              className="inline-flex h-[26px] items-center gap-1.5 rounded-control bg-neutral-soft px-2 font-mono text-xs text-foreground"
            >
              {`{{${name}}}`}
              {required && <span className="font-sans font-semibold text-danger">required</span>}
            </li>
          )
        })}
      </ul>
    </div>
  )
}
