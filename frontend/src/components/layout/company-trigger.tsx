import { Building2, ChevronsUpDown, Layers } from 'lucide-react'
import type { ComponentProps } from 'react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import { RailTip } from './rail-tip'

/** `full` in the sidebar and drawer, `header` on the blocked page, `rail` is the icon in the 64 px rail. */
export type SwitcherVariant = 'full' | 'header' | 'rail'

type Props = Readonly<{ name: string | undefined; variant: SwitcherVariant; inConsole?: boolean } & ComponentProps<'button'>>

/** The button that names where the user is. It is the menu's trigger once the menu has loaded and a plain button until then. */
export function CompanyTrigger({ name, variant, inConsole = false, className, ...props }: Props) {
  // No name: the company of the page is gone (AC-33.23), so the button only offers the others.
  const label = name === undefined ? 'Switch workspace' : `Workspace: ${name}. Switch workspace`
  const Icon = inConsole ? Layers : Building2
  if (variant === 'rail') {
    return (
      <Button type="button" variant="ghost" size="icon" aria-label={label} className={cn('group relative text-muted-foreground', className)} {...props}>
        <Icon />
        <RailTip label={name ?? label} />
      </Button>
    )
  }
  return (
    <Button type="button" variant="secondary" aria-label={label} title={name ?? label} className={cn('justify-between gap-2 font-semibold', variant === 'full' ? 'w-full' : 'w-55', className)} {...props}>
      <Icon className="text-muted-foreground" />
      <span className="min-w-0 flex-1 truncate text-left">{name ?? label}</span>
      <ChevronsUpDown className="size-3.5 text-muted-foreground" />
    </Button>
  )
}
