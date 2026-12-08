import { vi } from 'vitest'
import type { Induction, InductionItem } from '@/features/hr/portal/portal-induction-api'

export const quizItem: InductionItem = {
  versionId: 'v-1',
  title: 'Chiller safety',
  version: 2,
  hasQuiz: true,
  questions: [
    { text: 'Is the chiller door kept shut?', options: ['Yes', 'No'] },
    { text: 'What is the chiller temperature?', options: ['0 to 4 C', '10 C', '20 C'] },
  ],
  completed: false,
  completedAt: null,
  attempts: 0,
}

export const readItem: InductionItem = {
  versionId: 'v-2',
  title: 'Fire plan',
  version: 1,
  hasQuiz: false,
  questions: [],
  completed: false,
  completedAt: null,
  attempts: 0,
}

export const inductionOf = (items: InductionItem[]): Induction => ({ items, allCompleted: items.every((item) => item.completed) })

type Callback = (entries: { isIntersecting: boolean; target: Element }[]) => void

/**
 * Replaces IntersectionObserver so a test decides when a document has been scrolled to its end: `reachEnd(title)`
 * reports the end sentinel of that document's pages as visible. Call `restore()` after the test.
 */
export function stubScrolling() {
  const watchers: { callback: Callback; targets: Element[] }[] = []
  vi.stubGlobal(
    'IntersectionObserver',
    class {
      readonly entry = { callback: undefined as unknown as Callback, targets: [] as Element[] }
      constructor(callback: Callback) {
        this.entry.callback = callback
        watchers.push(this.entry)
      }
      observe = (element: Element) => void this.entry.targets.push(element)
      unobserve = vi.fn()
      disconnect = vi.fn()
    },
  )
  return {
    reachEnd(title: string) {
      const sentinel = document.querySelector(`[aria-label="${title} pages"] [data-testid="pdf-end"]`)
      const watcher = watchers.find((candidate) => sentinel && candidate.targets.includes(sentinel))
      if (!sentinel || !watcher) throw new Error(`No end watcher for ${title}`)
      watcher.callback([{ isIntersecting: true, target: sentinel }])
    },
    restore: () => void Reflect.deleteProperty(globalThis, 'IntersectionObserver'),
  }
}
