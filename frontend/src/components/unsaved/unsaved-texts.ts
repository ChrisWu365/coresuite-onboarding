/**
 * What the one question says: about unsaved input, or about leaving while a save is running: `running` for the import
 * (AC-54.24), `saving` for a bulk action (AC-53.11), `activating` for a run of activations (AC-62.12).
 */
export type UnsavedWording = 'discard' | 'running' | 'saving' | 'activating'

export const unsavedTexts: Record<UnsavedWording, Readonly<{ title: string; text: string; keep: string; leave: string }>> = {
  discard: { title: 'Discard changes?', text: 'What you entered has not been saved.', keep: 'Keep editing', leave: 'Discard changes' },
  running: {
    title: 'The import is still running',
    text: 'Either everyone is imported or nobody. If you leave now, you do not see the result here: look in the employee list.',
    keep: 'Stay on this page',
    leave: 'Leave',
  },
  saving: {
    title: 'This is still being saved',
    text: 'If you leave now, you do not see here who it was saved for.',
    keep: 'Stay on this page',
    leave: 'Leave',
  },
  activating: {
    title: 'The activation is still running',
    text: 'If you leave now, people already activated stay activated and the rest do not follow.',
    keep: 'Stay on this page',
    leave: 'Leave',
  },
}
