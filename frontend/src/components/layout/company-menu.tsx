import { useNavigate } from '@tanstack/react-router'
import { Check, Layers } from 'lucide-react'
import { DropdownMenu } from 'radix-ui'
import { useRef } from 'react'
import type { TenantSummary } from '@/api/me-api'
import { useConfirmLeave } from '@/components/unsaved/use-unsaved'
import { CompanyTrigger, type SwitcherVariant } from './company-trigger'
import { menuContent, menuItem, menuSeparator } from './menu-styles'
import { switchTenant } from './tenant-choice'
import { consoleValue } from './workspace-value'

export type WorkspaceMenuProps = Readonly<{
  tenants: readonly TenantSummary[]
  /** The ticked entry: the open company's id, `consoleValue`, or nothing when the page's company is gone. */
  current: string | undefined
  name: string | undefined
  variant: SwitcherVariant
  /** Offers "Platform Admin": the account has the platform right. */
  platform: boolean
}>

/**
 * AC-29.31 / AC-37.12 / AC-45.9: every company of the user, the current one ticked, those without access marked in words, then
 * the console. A Radix menu: arrow keys, type-ahead, Escape and focus return come with it. Choosing another company loads its
 * dashboard afresh; the console is a client-side navigation.
 */
export default function CompanyMenu({ tenants, current, name, variant, platform }: WorkspaceMenuProps) {
  const navigate = useNavigate()
  const { confirmLeave } = useConfirmLeave()
  // The menu's item is gone by the time the question closes, so the focus goes back to the menu's button.
  const button = useRef<HTMLButtonElement>(null)
  function choose(value: string) {
    // Radix reports the ticked item too; choosing the open company must not reload the page and lose unsaved input.
    if (value === current) return
    if (value === consoleValue) void navigate({ to: '/platform' })
    // Asked before the new company is stored: a switch is a page load (AC-48.17).
    else confirmLeave(() => switchTenant(value), button.current)
  }
  return (
    <DropdownMenu.Root>
      <DropdownMenu.Trigger asChild>
        <CompanyTrigger ref={button} name={name} variant={variant} inConsole={current === consoleValue} />
      </DropdownMenu.Trigger>
      <DropdownMenu.Portal>
        <DropdownMenu.Content
          aria-label="Workspaces"
          aria-labelledby={undefined}
          align={variant === 'header' ? 'end' : 'start'}
          side={variant === 'rail' ? 'right' : 'bottom'}
          sideOffset={6}
          className={menuContent}
        >
          <DropdownMenu.RadioGroup value={current ?? ''} onValueChange={choose}>
            {tenants.length > 0 ? (
              <DropdownMenu.Label className="px-2 pt-1.5 pb-1 text-xs font-semibold text-muted-foreground">Your companies</DropdownMenu.Label>
            ) : (
              <p className="p-2 text-[13px] text-muted-foreground">You do not belong to a company.</p>
            )}
            {tenants.map((tenant) => (
              <Entry key={tenant.id} value={tenant.id}>
                <span className="min-w-0 flex-1 [overflow-wrap:anywhere]">{tenant.name}</span>
                {!tenant.hasAccess && <span className="text-xs whitespace-nowrap text-muted-foreground">No access</span>}
              </Entry>
            ))}
            {platform && (
              <>
                <DropdownMenu.Separator className={menuSeparator} />
                <Entry value={consoleValue}>
                  <Layers aria-hidden="true" className="size-4 text-muted-foreground" />
                  <span>Platform Admin</span>
                </Entry>
              </>
            )}
          </DropdownMenu.RadioGroup>
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  )
}

function Entry({ value, children }: Readonly<{ value: string; children: React.ReactNode }>) {
  return (
    <DropdownMenu.RadioItem value={value} className={menuItem}>
      <span className="flex w-4 flex-none text-accent">
        <DropdownMenu.ItemIndicator>
          <Check aria-hidden="true" className="size-4" />
        </DropdownMenu.ItemIndicator>
      </span>
      {children}
    </DropdownMenu.RadioItem>
  )
}
