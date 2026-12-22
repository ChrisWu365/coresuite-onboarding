import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import type { TenantDetail } from './platform-api'
import { ReplyToDialog } from './reply-to-dialog'

type Props = Readonly<{
  company: TenantDetail
  onDone: (company: TenantDetail, title: string, text: string) => void
  onStale: () => void
}>

/** AC-34.20: the address replies to the company's emails go to, or none. */
export function EmailSettingsCard({ company, onDone, onStale }: Props) {
  const [open, setOpen] = useState(false)
  const finish = (next: TenantDetail) => {
    setOpen(false)
    if (next.replyTo) onDone(next, 'Reply-to address saved', 'Replies to its emails go there.')
    else onDone(next, 'Reply-to address cleared', 'Replies to its emails are not delivered anywhere.')
  }
  return (
    <Card>
      <CardHeader title="Email settings" />
      <CardContent className="flex flex-wrap items-center gap-x-4 gap-y-2">
        <div className="min-w-60 flex-1">
          <div className="text-xs text-muted-foreground">Reply-to address</div>
          {company.replyTo ? (
            <div className="font-medium text-foreground [overflow-wrap:anywhere]">{company.replyTo}</div>
          ) : (
            <div className="text-muted-foreground">None: replies are not delivered anywhere</div>
          )}
        </div>
        <Button variant="secondary" onClick={() => setOpen(true)}>
          Change
        </Button>
      </CardContent>
      {open && (
        <ReplyToDialog
          company={company}
          onClose={() => setOpen(false)}
          onDone={finish}
          onStale={() => {
            setOpen(false)
            onStale()
          }}
        />
      )}
    </Card>
  )
}
