import { createRouter } from '@tanstack/react-router'
import { describe, expect, it } from 'vitest'
import { routeTree } from '@/routeTree.gen'
import { canOpen, type PageAccess } from './area-access'

type Page = { id: string; options: { staticData?: { access?: PageAccess } } }

const appPages = () =>
  Object.values(createRouter({ routeTree }).routesById as unknown as Record<string, Page>).filter((route) => /^\/app\//.test(route.id))

describe('AC-45.5 the access each company page declares', () => {
  it('AC-31.15 is declared by every page of the whole route tree under /app, so a new one without it fails here', () => {
    const pages = appPages()

    expect(pages.length).toBeGreaterThan(10)
    expect(pages.filter((route) => route.options.staticData?.access === undefined).map((route) => route.id)).toEqual([])
  })

  it('AC-45.4 gives each area its read permission', () => {
    const declared = Object.fromEntries(appPages().map((route) => [route.id, route.options.staticData?.access]))

    expect(declared).toMatchObject({
      '/app/': 'every-member',
      '/app/$': 'every-member',
      '/app/candidates/': 'candidates.read',
      '/app/candidates/$candidateId': 'candidates.read',
      '/app/employees/': 'employees.read',
      '/app/employees/$employeeId': 'employees.read',
      '/app/employees/import': ['employees.manage', 'sites.manage', 'sensitive_data.read', 'pay.read'],
      '/app/contracts/': 'contract_templates.read',
      '/app/contracts/$templateId': 'contract_templates.read',
      '/app/hs-documents/': 'hs.read',
      '/app/hs-documents/$hsDocumentId': 'hs.read',
      '/app/sites/': 'sites.read',
      '/app/sites/$siteId': 'sites.read',
      '/app/email-outbox': 'emails.read',
      '/app/email-templates/': 'emails.read',
      '/app/email-templates/$key': 'emails.read',
      '/app/members': 'members.read',
      '/app/roles': 'roles.manage',
      '/app/export': 'company_data.export',
    })
  })

  it('AC-45.5 opens only what is declared and held, and refuses a page that declares nothing', () => {
    expect(canOpen(['sites.read'], 'sites.read')).toBe(true)
    expect(canOpen(['sites.read'], 'employees.read')).toBe(false)
    expect(canOpen(undefined, 'sites.read')).toBe(false)
    expect(canOpen([], 'every-member')).toBe(true)
    expect(canOpen(['sites.read'], undefined)).toBe(false)
  })

  it('AC-54.1 needs every permission of a page that declares a list', () => {
    expect(canOpen(['sites.manage', 'employees.manage'], ['employees.manage', 'sites.manage'])).toBe(true)
    expect(canOpen(['employees.manage'], ['employees.manage', 'sites.manage'])).toBe(false)
    expect(canOpen(undefined, ['employees.manage'])).toBe(false)
  })
})

describe('AC-45.5 the routes outside the guarded areas', () => {
  it('AC-45.5 AC-45.6 are exactly these, so a page added beside /app and /platform, without a guard, fails here', () => {
    const ids = Object.keys(createRouter({ routeTree }).routesById)

    expect(ids.filter((id) => !/^\/(app|platform)(\/|$)/.test(id)).sort()).toEqual(
      ['__root__', '/', '/$', '/apply/$token', '/auth/callback', '/_portal', '/_portal/onboard/$token', '/_portal/hs/$token'].sort(),
    )
  })
})
