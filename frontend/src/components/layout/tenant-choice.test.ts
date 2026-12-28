import { afterEach, describe, expect, it, vi } from 'vitest'
import type { TenantSummary } from '@/api/me-api'
import { inRole } from '@/test/roles'
import { loadHome } from './page-load'
import { chooseTenant, rememberedTenant, rememberTenant, switchTenant } from './tenant-choice'

vi.mock('./page-load')

const tenant = (id: string, over: Partial<TenantSummary> = {}): TenantSummary => ({ id, name: id, status: 'Active', hasAccess: true, ...inRole(), ...over })
const list = [tenant('a', { status: 'Suspended', hasAccess: false }), tenant('b'), tenant('c')]

afterEach(() => {
  localStorage.clear()
  window.history.replaceState(null, '', '/')
  vi.restoreAllMocks()
})

describe('the company a page load works in', () => {
  it('AC-37.9 is the tab choice first, then the last one used in this browser', () => {
    localStorage.setItem('coresuite.company.last', 'c')
    expect(chooseTenant(list)?.id).toBe('c')

    sessionStorage.setItem('coresuite.company', 'b')
    expect(chooseTenant(list)?.id).toBe('b')
  })

  it('AC-37.9 is the first by name with access when nothing is remembered', () => {
    expect(chooseTenant(list)?.id).toBe('b')
  })

  it('AC-37.9 is the first by name when no company has access', () => {
    expect(chooseTenant([tenant('x', { hasAccess: false }), tenant('y', { hasAccess: false })])?.id).toBe('x')
  })

  it('AC-37.9 ignores remembered companies the user no longer belongs to', () => {
    sessionStorage.setItem('coresuite.company', 'gone')
    localStorage.setItem('coresuite.company.last', 'also-gone')
    expect(chooseTenant(list)?.id).toBe('b')
  })

  it('AC-37.9 can open a remembered company that has no access', () => {
    localStorage.setItem('coresuite.company.last', 'a')
    expect(chooseTenant(list)?.id).toBe('a')
  })

  it('is nothing for a user without companies', () => {
    expect(chooseTenant([])).toBeUndefined()
  })

  it('AC-29.31 remembers the choice for the tab and the browser, and switching loads the dashboard', () => {
    switchTenant('c')

    expect(sessionStorage.getItem('coresuite.company')).toBe('c')
    expect(localStorage.getItem('coresuite.company.last')).toBe('c')
    expect(loadHome).toHaveBeenCalledOnce()
  })

  it('AC-37.9 keeps working when storage throws', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked')
    })

    expect(chooseTenant(list)?.id).toBe('b')
    expect(() => rememberTenant('b')).not.toThrow()
  })
})

describe('the company the address asks for', () => {
  const at = (search: string) => window.history.replaceState(null, '', `/${search}`)

  it('AC-33.8 opens the company in `?company=<id>`, remembers it like a switch, and removes it from the address', () => {
    at('?company=c&tab=1')

    expect(chooseTenant(list)?.id).toBe('c')

    expect(sessionStorage.getItem('coresuite.company')).toBe('c')
    expect(localStorage.getItem('coresuite.company.last')).toBe('c')
    expect(window.location.search).toBe('?tab=1')
  })

  it('AC-33.8 wins over the company chosen in this tab and the one used last', () => {
    sessionStorage.setItem('coresuite.company', 'b')
    localStorage.setItem('coresuite.company.last', 'a')
    at('?company=c')

    expect(chooseTenant(list)?.id).toBe('c')
  })

  it('AC-33.8 is used once: the next load opens the remembered company, not the address', () => {
    at('?company=c')
    chooseTenant(list)

    expect(chooseTenant(list)?.id).toBe('c') // remembered by the first call
    expect(window.location.search).toBe('')
  })

  it('AC-33.8 ignores an id the user does not belong to, and still removes it from the address', () => {
    at('?company=gone')

    expect(chooseTenant(list)?.id).toBe('b')
    expect(window.location.search).toBe('')
    expect(sessionStorage.getItem('coresuite.company')).toBeNull()
  })
})

describe('the company behind "Back to"', () => {
  it('AC-45.11 is read without using up ?company= and without writing storage', () => {
    localStorage.setItem('coresuite.company.last', 'c')
    window.history.replaceState(null, '', '/platform?company=b')
    const write = vi.spyOn(Storage.prototype, 'setItem')

    expect(rememberedTenant(list)?.id).toBe('c')

    expect(window.location.search).toBe('?company=b')
    expect(write).not.toHaveBeenCalled()
  })

  it('AC-45.11 is nothing for a user without a company', () => {
    expect(rememberedTenant([])).toBeUndefined()
  })
})
