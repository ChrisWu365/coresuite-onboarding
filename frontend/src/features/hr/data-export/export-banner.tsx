import type { ReactNode } from 'react'
import { Alert } from '@/components/ui/alert'
import { formatSize } from '@/features/hr/shared/documents-section'
import { filesText, isActive, type DataExport } from './data-export-api'

type Content = Readonly<{ tone: 'info' | 'success' | 'warning' | 'danger'; title: string; text: ReactNode }>

const openOnce = 'Open the ZIP once to check that your browser saved all of it.'

function completed(entry: DataExport): Content {
  const missing = Number(entry.missingFileCount ?? 0)
  if (missing > 0) {
    return {
      tone: 'warning',
      title: `${filesText(missing)} could not be included`,
      text: `The rest is complete. manifest.json in the ZIP names ${missing === 1 ? 'it and says' : 'them and says'} why. ${openOnce}`,
    }
  }
  return {
    tone: 'success',
    title: 'The whole file was sent',
    text: `${filesText(Number(entry.fileCount ?? 0))}, ${formatSize(entry.sizeBytes ?? 0)}. ${openOnce}`,
  }
}

const ended: Record<'Stopped' | 'Failed' | 'NotStarted', Content> = {
  Stopped: {
    tone: 'warning',
    title: 'The download was stopped',
    text: 'It was cancelled, the connection was lost or too slow, or the person lost access. If your browser saved a file, it is not complete: delete it. Then start a new export.',
  },
  Failed: {
    tone: 'danger',
    title: 'The export failed',
    text: 'Something went wrong on the server. If your browser saved a file, it is not complete: delete it. Then start a new export.',
  },
  NotStarted: { tone: 'warning', title: 'The download did not start', text: 'The browser may have blocked it. Start a new export.' },
}

function contentOf(entry: DataExport): Content {
  if (isActive(entry)) {
    return {
      tone: 'info',
      title: 'The export is running',
      text: 'Your browser shows the progress in its list of downloads. You can go on working; keep the browser open.',
    }
  }
  if (entry.status === 'Completed') return completed(entry)
  return ended[entry.status as keyof typeof ended]
}

/** AC-51.23: how the export that is followed stands. */
export function ExportBanner({ entry }: Readonly<{ entry: DataExport }>) {
  const { tone, title, text } = contentOf(entry)
  return (
    <Alert tone={tone} title={title}>
      {text}
    </Alert>
  )
}
