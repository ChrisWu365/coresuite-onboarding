import { Check } from 'lucide-react'
import { DropdownMenu } from 'radix-ui'
import type { TenantSummary } from '@/api/me-api'
import { CompanyTrigger, type SwitcherVariant } from './company-trigger'
import { switchTenant } from './tenant-choice'

type Props = Readonly<{ tenants: readonly TenantSummary[]; active: TenantSummary | undefined; variant: SwitcherVariant }>

/**
 * AC-29.31 / AC-37.12: every company of the user, the current one ticked, those without access marked in words.
 * A Radix menu: arrow keys, type-ahead, Escape and focus return come with it. Choosing another company loads the dashboard afresh.
 */
export default function CompanyMenu({ tenants, active, variant }: Props) {
  return (
    <DropdownMenu.Root>
      <DropdownMenu.Trigger asChild>
        <CompanyTrigger name={active?.name} variant={variant} />
      </DropdownMenu.Trigger>
      <DropdownMenu.Portal>
        <DropdownMenu.Content
          align={variant === 'header' ? 'end' : 'start'}
          side={variant === 'rail' ? 'right' : 'bottom'}
          sideOffset={6}
          className="z-[70] max-h-[min(24rem,var(--radix-dropdown-menu-content-available-height))] w-66 max-w-[calc(100vw-1rem)] overflow-y-auto rounded-card border border-border bg-popover p-1 text-sm text-popover-foreground shadow-lg"
        >
          {/* Radix reports the ticked item too; choosing the open company must not reload the page and lose unsaved input. */}
          <DropdownMenu.RadioGroup value={active?.id ?? ''} onValueChange={(id) => id !== active?.id && switchTenant(id)}>
            {tenants.map((tenant) => (
              <DropdownMenu.RadioItem
                key={tenant.id}
                value={tenant.id}
                className="flex min-h-9 cursor-pointer items-center gap-2 rounded-control px-2 py-1.5 outline-none select-none data-highlighted:bg-hover"
              >
                <span className="flex w-4 flex-none text-accent">
                  <DropdownMenu.ItemIndicator>
                    <Check aria-hidden="true" className="size-4" />
                  </DropdownMenu.ItemIndicator>
                </span>
                <span className="min-w-0 flex-1 [overflow-wrap:anywhere]">{tenant.name}</span>
                {!tenant.hasAccess && <span className="text-xs whitespace-nowrap text-muted-foreground">No access</span>}
              </DropdownMenu.RadioItem>
            ))}
          </DropdownMenu.RadioGroup>
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  )
}
