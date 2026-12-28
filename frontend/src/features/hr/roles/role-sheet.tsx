import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { useUnsavedForm } from '@/components/unsaved/use-unsaved'
import { PermissionPicker } from './permission-picker'
import { RoleForm } from './role-form'
import type { PermissionInfo, Role } from './roles-api'

export type OpenSheet =
  | { kind: 'create' }
  /** `revision` remounts the form after a reload, so it starts from the current version. */
  | { kind: 'edit'; role: Role; revision: number }
  | { kind: 'view'; role: Role }

type Props = Readonly<{
  open: OpenSheet
  infos: readonly PermissionInfo[]
  onClose: () => void
  onSaved: () => void
  onGone: () => void
  onReload: () => void
}>

function describe(open: OpenSheet) {
  switch (open.kind) {
    case 'create':
      return { title: 'New role', text: 'Choose what members with this role may do.' }
    case 'edit':
      return { title: 'Edit role', text: 'Members with this role get the change with their next request.' }
    case 'view':
      return {
        title: open.role.name,
        text: open.role.isSystem ? 'A system role. It cannot be changed.' : 'You cannot change this role, because it holds permissions that you do not hold.',
      }
  }
}

export function RoleSheet({ open, infos, onClose, onSaved, onGone, onReload }: Props) {
  const guard = useUnsavedForm()
  // AC-48.16: the sheet cannot be closed while the save is in flight.
  const [pending, setPending] = useState(false)
  const close = () => {
    if (!pending) guard.requestClose(onClose)
  }
  const { title, text } = describe(open)

  return (
    <Sheet open onOpenChange={(next) => !next && close()}>
      <SheetContent className="data-[side=right]:sm:max-w-[560px]">
        <SheetHeader>
          <SheetTitle className="[overflow-wrap:anywhere]">{title}</SheetTitle>
          <SheetDescription>{text}</SheetDescription>
        </SheetHeader>
        {open.kind === 'view' ? (
          <>
            <div className="flex-1 overflow-y-auto px-4">
              <PermissionPicker infos={infos} chosen={open.role.permissions} />
            </div>
            <SheetFooter className="flex-row justify-end border-t border-border">
              {/* "Close" is the X's name too. */}
              <Button type="button" variant="secondary" onClick={onClose}>
                Close
              </Button>
            </SheetFooter>
          </>
        ) : (
          <RoleForm
            key={open.kind === 'edit' ? `${open.role.id}-${open.revision}` : 'new'}
            guard={guard}
            role={open.kind === 'edit' ? open.role : undefined}
            infos={infos}
            onSaved={onSaved}
            onGone={onGone}
            onReload={onReload}
            onCancel={close}
            onPending={setPending}
          />
        )}
      </SheetContent>
    </Sheet>
  )
}
