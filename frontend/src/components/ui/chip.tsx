import * as React from 'react'
import { cn } from 'cn'

/** A small neutral label for a value that is not a status (a site name). Statuses use `Badge`. */
export function Chip({ className, ...props }: React.ComponentProps<'span'>) {
  return (
    <span
      data-slot="chip"
      className={cn('inline-flex h-[22px] items-center rounded-control bg-neutral-soft px-2 text-xs font-medium whitespace-nowrap text-body', className)}
      {...props}
    />
  )
}
