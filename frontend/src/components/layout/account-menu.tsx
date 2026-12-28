import { DoorOpen, LogOut, ShieldCheck } from 'lucide-react'
import { DropdownMenu } from 'radix-ui'
import { lazy, Suspense, useEffect, useRef, useState, type MouseEvent } from 'react'
import { signOut } from '@/auth/userManager'
import { useConfirmLeave } from '@/components/unsaved/use-unsaved'
import { AccountTrigger, type AccountTriggerProps } from './account-trigger'
import { menuContent, menuItem, menuSeparator } from './menu-styles'
import { loadAccountSecurity } from './page-load'

// The dialog (Radix) is a chunk of its own, loaded when "Leave company" is first chosen.
const LeaveCompanyDialog = lazy(() => import('./leave-company-dialog'))

/**
 * AC-45.13 / AC-45.14: Account security, Leave company (only with a company to leave) and Sign out. The leave dialog lives
 * here and not in the menu, which closes when an item is chosen.
 */
export default function AccountMenu({ company, ...trigger }: AccountTriggerProps & Readonly<{ company: string | undefined }>) {
  const [leaving, setLeaving] = useState(false)
  const button = useRef<HTMLButtonElement>(null)
  // The dialog was opened by a menu item that no longer exists, so focus is put back on the menu's button when it closes.
  const wasLeaving = useRef(false)
  useEffect(() => {
    if (wasLeaving.current && !leaving) button.current?.focus()
    wasLeaving.current = leaving
  }, [leaving])
  const { email, role, collapsed } = trigger
  const [open, setOpen] = useState(false)
  const { hasUnsaved, confirmLeave } = useConfirmLeave()

  // AC-48.17: a plain link ends the page, so unsaved input is asked about first. A click that opens another tab loses nothing.
  function followAccountLink(event: MouseEvent) {
    if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || !hasUnsaved()) return
    event.preventDefault()
    setOpen(false)
    confirmLeave(loadAccountSecurity, button.current)
  }

  return (
    <>
      <DropdownMenu.Root open={open} onOpenChange={setOpen}>
        <DropdownMenu.Trigger asChild>
          <AccountTrigger ref={button} {...trigger} />
        </DropdownMenu.Trigger>
        <DropdownMenu.Portal>
          <DropdownMenu.Content
            aria-label="Account"
            aria-labelledby={undefined}
            side={collapsed ? 'right' : 'top'}
            align={collapsed ? 'end' : 'start'}
            sideOffset={6}
            className={menuContent}
          >
            {email && (
              <>
                <div className="px-2 pt-1.5 pb-2 text-xs text-muted-foreground">
                  Signed in as<p className="text-[13px] font-semibold [overflow-wrap:anywhere] text-foreground">{email}</p>
                  {role}
                </div>
                <DropdownMenu.Separator className={menuSeparator} />
              </>
            )}
            {/* AC-32.6: a server-rendered page behind Caddy, so a plain link (a full page load), not a router link. */}
            <DropdownMenu.Item asChild className={menuItem}>
              <a href="/account/security" onClick={followAccountLink}>
                <ShieldCheck aria-hidden="true" className="size-4 text-muted-foreground" />
                Account security
              </a>
            </DropdownMenu.Item>
            {company && (
              <DropdownMenu.Item className={menuItem} onSelect={() => setLeaving(true)}>
                <DoorOpen aria-hidden="true" className="size-4 text-muted-foreground" />
                Leave company
              </DropdownMenu.Item>
            )}
            <DropdownMenu.Separator className={menuSeparator} />
            <DropdownMenu.Item className={menuItem} onSelect={() => confirmLeave(() => void signOut(), button.current)}>
              <LogOut aria-hidden="true" className="size-4 text-muted-foreground" />
              Sign out
            </DropdownMenu.Item>
          </DropdownMenu.Content>
        </DropdownMenu.Portal>
      </DropdownMenu.Root>
      {company && leaving && (
        <Suspense fallback={null}>
          <LeaveCompanyDialog company={company} onClose={() => setLeaving(false)} />
        </Suspense>
      )}
    </>
  )
}
