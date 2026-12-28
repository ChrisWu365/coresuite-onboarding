/** What the one question says: about unsaved input, or about leaving while a save is running (AC-54.24). */
export type UnsavedWording = 'discard' | 'running'

export const unsavedTexts: Record<UnsavedWording, Readonly<{ title: string; text: string; keep: string; leave: string }>> = {
  discard: { title: 'Discard changes?', text: 'What you entered has not been saved.', keep: 'Keep editing', leave: 'Discard changes' },
  running: {
    title: 'The import is still running',
    text: 'Either everyone is imported or nobody. If you leave now, you do not see the result here: look in the employee list.',
    keep: 'Stay on this page',
    leave: 'Leave',
  },
}
