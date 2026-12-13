import { describe, expect, it } from 'vitest'

const sources = import.meta.glob<string>(
  '../{contract-templates,email-templates,email-outbox,hs-documents,sites}/*.tsx',
  { query: '?raw', import: 'default', eager: true },
)
const files = Object.entries(sources).filter(([path]) => !path.endsWith('.test.tsx'))

// AC-25.14: the public portals follow the same status-badge rule (ESLint already covers their colours and file inputs).
const portalSources = import.meta.glob<string>(['./portal-states.tsx', '../portal/*.tsx', '../hs-portal/*.tsx'], {
  query: '?raw',
  import: 'default',
  eager: true,
})
const portalFiles = Object.entries(portalSources).filter(([path]) => !path.endsWith('.test.tsx'))

describe('AC-24.16 admin screens use the shared building blocks', () => {
  it('finds the admin screen sources', () => {
    expect(files.length).toBeGreaterThan(10)
  })

  it('AC-24.16 adds no raw file input and no palette colour class', () => {
    const palette = /\b(?:bg|text|border|ring)-(?:slate|gray|zinc|neutral|red|rose|amber|yellow|green|emerald|indigo|blue|sky)-\d{2,3}\b/
    for (const [path, source] of files) {
      expect(source, path).not.toMatch(/type=["']file["']/)
      expect(source, path).not.toMatch(palette)
    }
  })

  it('AC-24.16 shows a domain status only through StatusBadge, never a hand-built Badge with a status word', () => {
    for (const [path, source] of files) {
      expect(source, path).not.toMatch(/<Badge[^>]*>\s*(?:Active|Inactive|Pending|Sent|Failed|Cancelled)\s*</)
    }
  })

  it('AC-25.14 finds the portal sources and shows their statuses only through StatusBadge', () => {
    expect(portalFiles.length).toBeGreaterThan(20)
    for (const [path, source] of portalFiles) {
      expect(source, path).not.toMatch(/<Badge[^>]*>\s*(?:Active|Inactive|Pending|Sent|Failed|Cancelled|Acknowledged|Completed)\s*</)
    }
  })
})
