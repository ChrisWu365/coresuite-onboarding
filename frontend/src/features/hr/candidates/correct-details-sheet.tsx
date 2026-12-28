import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { useUnsavedForm } from '@/components/unsaved/use-unsaved'
import type { CandidateDetail, IssuedLink } from './candidates-api'
import { CorrectDetailsForm } from './correct-details-form'
import { SubmissionLinkPanel } from './submission-link-panel'

type Props = Readonly<{
  candidate: CandidateDetail
  onConflict: (message: string) => void
  onClose: () => void
}>

/** AC-46.15 to 46.21: what HR entered in the invitation. A changed email turns the sheet into the result of the new link. */
export function CorrectDetailsSheet({ candidate, onConflict, onClose }: Props) {
  const [result, setResult] = useState<{ link: IssuedLink; to: string }>()
  const [pending, setPending] = useState(false)
  const form = useUnsavedForm()
  const close = () => {
    if (!pending) form.requestClose(onClose)
  }

  return (
    <Sheet open onOpenChange={(open) => !open && close()}>
      <SheetContent className="overflow-y-auto data-[side=right]:sm:max-w-[480px]">
        <SheetHeader>
          <SheetTitle>{result ? 'Details corrected' : 'Correct details'}</SheetTitle>
          <SheetDescription>
            {result ? 'The changes are saved.' : 'What HR entered in the invitation. The candidate corrects their own answers through the link.'}
          </SheetDescription>
        </SheetHeader>
        {result ? (
          <>
            <div className="px-4">
              <SubmissionLinkPanel link={result.link} to={result.to} />
            </div>
            <SheetFooter>
              <Button type="button" onClick={onClose}>
                Done
              </Button>
            </SheetFooter>
          </>
        ) : (
          <CorrectDetailsForm
            guard={form}
            candidate={candidate}
            onSaved={(link, to) => (link ? setResult({ link, to }) : onClose())}
            onPending={setPending}
            onConflict={onConflict}
            onCancel={close}
          />
        )}
      </SheetContent>
    </Sheet>
  )
}
