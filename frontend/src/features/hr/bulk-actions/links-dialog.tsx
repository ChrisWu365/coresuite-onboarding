import { useEffect, useRef } from 'react'
import { bulkEmailLinks } from './bulk-actions-api'
import { BulkDialog, type ActionProps } from './bulk-dialog'
import { linkEmailText, type ActionTexts } from './bulk-texts'
import { useBulkFlow } from './use-bulk-flow'

const texts: ActionTexts = {
  confirm: 'Email',
  will: 'will get an email with a new link',
  did: 'will get an email with a new link',
  emails: linkEmailText,
  alreadyAssigned: '',
}

/** There is nothing to fill in: the dialog opens at the check. */
export function LinksDialog({ ids, onReturnFocus, onClose }: ActionProps) {
  const flow = useBulkFlow({ name: 'checking' })
  const started = useRef(false)
  useEffect(() => {
    if (started.current) return
    started.current = true
    flow.check((validateOnly) => bulkEmailLinks({ employeeIds: ids, validateOnly }))
  }, [flow, ids])

  return <BulkDialog title="Email H&S links" flow={flow} texts={texts} onReturnFocus={onReturnFocus} onClose={onClose} />
}
