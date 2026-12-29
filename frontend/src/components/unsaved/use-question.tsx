import { useEffect, useEffectEvent, useState, type ComponentProps } from 'react'
import type UnsavedQuestion from './unsaved-question'
import { unsavedTexts } from './unsaved-texts'

/**
 * The "Discard changes?" dialog while it is `needed`: a chunk of its own, fetched as soon as a form is changed. The fetch can
 * fail (offline, or a deploy replaced the hashed files under an open tab). That must never unmount the page, so this is not
 * `lazy`, which throws to the root error page: the browser asks instead, and the next time the dialog is fetched again.
 */
export function useQuestion(changed: boolean, needed: boolean, props: ComponentProps<typeof UnsavedQuestion>) {
  const [Question, setQuestion] = useState<typeof UnsavedQuestion>()
  const askBrowser = useEffectEvent(() => {
    const { title, text } = unsavedTexts[props.wording]
    if (window.confirm(`${title}\n${text}`)) props.onDiscard()
    else props.onKeep()
  })

  useEffect(() => {
    if (Question || !(changed || needed)) return
    let current = true
    import('./unsaved-question').then(
      (module) => {
        if (current) setQuestion(() => module.default)
      },
      () => {
        if (current && needed) askBrowser()
      },
    )
    return () => {
      current = false
    }
  }, [Question, changed, needed])

  return needed && Question ? <Question {...props} /> : null
}
