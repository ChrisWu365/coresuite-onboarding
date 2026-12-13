import type { ComponentProps } from 'react'
import { cn } from 'cn'

/**
 * A radio input inside a 44 px bordered tile: the whole tile selects (health Yes / No, quiz options). The real input stays
 * visible and focusable, so the keyboard and screen readers get a normal radio group.
 */
export function OptionTile({ children, className, ...inputProps }: Omit<ComponentProps<'input'>, 'type'>) {
  return (
    <label
      className={cn(
        'flex min-h-11 cursor-pointer items-center gap-2.5 rounded-lg border border-border-strong bg-surface px-3 py-2 text-sm text-foreground has-[:checked]:border-accent has-[:checked]:bg-accent-soft has-[:disabled]:cursor-not-allowed has-[:disabled]:opacity-60 has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring',
        className,
      )}
    >
      <input {...inputProps} type="radio" className="size-[18px] shrink-0 accent-accent" />
      <span>{children}</span>
    </label>
  )
}
