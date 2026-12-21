import { Building2, ChevronsUpDown } from 'lucide-react'
import type { ComponentProps } from 'react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import { RailTip } from './rail-tip'

/** `full` in the sidebar and drawer, `header` on the blocked page, `rail` is the icon in the 64 px rail. */
export type SwitcherVariant = 'full' | 'header' | 'rail'

/** The button that names the current company. It is the menu's trigger once the menu has loaded and a plain button until then. */
export function CompanyTrigger({ name, variant, className, ...props }: Readonly<{ name: string | undefined; variant: SwitcherVariant } & ComponentProps<'button'>>) {
  // No name: the company of the page is gone (AC-33.23), so the button only offers the others.
  const label = name === undefined ? 'Switch company' : `Company: ${name}. Switch company`
  if (variant === 'rail') {
    return (
      <Button type="button" variant="ghost" size="icon" aria-label={label} className={cn('group relative text-muted-foreground', className)} {...props}>
        <Building2 />
        <RailTip label={name === undefined ? label : `Company: ${name}`} />
      </Button>
    )
  }
  return (
    <Button type="button" variant="secondary" aria-label={label} title={label} className={cn('justify-between gap-2 font-semibold', variant === 'full' ? 'w-full' : 'w-55', className)} {...props}>
      <Building2 className="text-muted-foreground" />
      <span className="min-w-0 flex-1 truncate text-left">{name ?? 'Switch company'}</span>
      <ChevronsUpDown className="size-3.5 text-muted-foreground" />
    </Button>
  )
}
