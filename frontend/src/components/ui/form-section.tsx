import type { ReactNode } from 'react'

/** A titled group of fields in a long form (more than six fields): a `fieldset` with a legend and a hairline. */
export function FormSection({ title, children }: Readonly<{ title: string; children: ReactNode }>) {
  return (
    <fieldset className="flex flex-col gap-3.5">
      <legend className="w-full border-b border-border pb-2.5 text-[13px] font-semibold text-foreground">{title}</legend>
      {children}
    </fieldset>
  )
}
