import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { company, harbour, leaving, servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'
import type { DeletedTenant } from './platform-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const entry: DeletedTenant = {
  id: 'd-1',
  tenantId: 't-gone',
  reason: 'CompanyAsked',
  requestedAt: '2026-08-03T22:00:00Z',
  requestedBy: 'account-1',
  deletedAt: '2026-11-01T22:00:00Z',
  status: 'DeletingFiles',
  rowCounts: [
    { name: 'hr.employees', count: 214 },
    { name: 'identity.audit_logs', count: 9120 },
    { name: 'identity.AspNetUsers', count: 2 },
  ],
  fileCount: 1120,
  filesLeft: 3,
}

const card = async () => within((await screen.findByRole('heading', { name: 'Deleted companies' })).closest('section')!)

describe('deleted companies', () => {
  it('AC-60.13 AC-60.18 AC-60.19 lists ids, numbers per kind, files left and what a deletion does not reach', async () => {
    servePlatform({ deleted: [entry] })
    renderApp('/platform')
    const deleted = await card()
    expect(await deleted.findByText('t-gone')).toBeTruthy()
    expect(deleted.getByText('The company asked for it')).toBeTruthy()
    expect(deleted.getByText('4 Aug 2026')).toBeTruthy()
    expect(deleted.getByText('2 Nov 2026')).toBeTruthy()
    expect(deleted.getByText('9,336 rows, 1,120 files')).toBeTruthy()
    expect(deleted.getByText('Employees 214, Audit logs 9,120, Accounts 2. Deleted by account account-1.')).toBeTruthy()
    expect(deleted.getByText('3 files left')).toBeTruthy()
    expect(deleted.getByText('Read-only')).toBeTruthy()
    expect(deleted.getByText('What a deletion does not reach')).toBeTruthy()
  })

  it('AC-60.18 says when there are none', async () => {
    servePlatform()
    renderApp('/platform')
    expect(await (await card()).findByText('No deleted companies')).toBeTruthy()
    expect((await card()).getByText('What a deletion does not reach')).toBeTruthy()
  })

  it('AC-60.18 offers Retry when the list cannot be loaded', async () => {
    servePlatform({ deleted: { status: 500, body: { title: 'Server error', status: 500 } } })
    renderApp('/platform')
    const deleted = await card()
    expect(await deleted.findByText('The deleted companies could not be loaded.')).toBeTruthy()
    fireEvent.click(deleted.getByRole('button', { name: 'Retry' }))
    expect(await deleted.findByText('The deleted companies could not be loaded.')).toBeTruthy()
  })

  it('AC-60.4 AC-60.22 shows the day or the hold of a leaving company in the list', async () => {
    servePlatform({ companies: [harbour, leaving(), leaving({ onHold: true }, company('t-coastal', 'Coastal Hire'))] })
    renderApp('/platform')
    const row = async (name: string) => within((await screen.findByRole('link', { name })).closest('tr')!)
    expect((await row('Summit Staffing')).getByText('Deleted on 30 Mar 2027')).toBeTruthy()
    expect((await row('Summit Staffing')).getByText('Leaving').getAttribute('data-tone')).toBe('warning')
    expect((await row('Coastal Hire')).getByText('Deletion on hold')).toBeTruthy()
    expect(screen.queryByText('Expired')).toBeNull()
  })
})
