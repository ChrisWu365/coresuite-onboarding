import type { components } from '@/api/schema'
import { mockApi } from './render-app'

type DataExport = components['schemas']['DataExportResponse']

export function exportOf(change: Partial<DataExport> = {}): DataExport {
  return {
    id: 'export-1',
    requestedByEmail: 'mere.tane@example.com',
    requestedAt: '2026-12-29T21:12:00Z',
    status: 'Completed',
    endedAt: '2026-12-29T21:20:00Z',
    fileCount: 6412,
    missingFileCount: 0,
    sizeBytes: 1_932_735_283,
    ...change,
  }
}

type Reply = { status: number; body?: unknown }

/** Serves the list (changeable through `exports`) and answers a new request with `create`; records what was asked. */
export function serveExports(exports: DataExport[], create: () => Reply = () => ({ status: 500 })) {
  let lists = 0
  const posts: unknown[] = []
  const server = { exports, lists: () => lists, posts: () => posts }
  mockApi((method, url, body) => {
    if (url.pathname !== '/api/admin/data-exports') return { status: 200, body: {} }
    if (method === 'POST') {
      posts.push(body)
      return create()
    }
    lists += 1
    return { status: 200, body: { exports: server.exports } }
  })
  return server
}
