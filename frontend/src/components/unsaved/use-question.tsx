import type { ComponentProps } from 'react'
import { useChunk } from '@/lib/use-chunk'
import type UnsavedQuestion from './unsaved-question'
import { unsavedTexts } from './unsaved-texts'

const loadQuestion = () => import('./unsaved-question')

/**
 * The "Discard changes?" dialog while it is `needed`: a chunk of its own, fetched as soon as a form is changed. The fetch can
 * fail (see `useChunk`), which must never unmount the page: the browser asks instead, and the next time the dialog is fetched
 * again.
 */
export function useQuestion(changed: boolean, needed: boolean, props: ComponentProps<typeof UnsavedQuestion>) {
  const question = useChunk(loadQuestion, changed || needed, needed, () => {
    if (!needed) return
    const { title, text } = unsavedTexts[props.wording]
    if (window.confirm(`${title}\n${text}`)) props.onDiscard()
    else props.onKeep()
  })

  return needed && question ? <question.Part {...props} /> : null
}
