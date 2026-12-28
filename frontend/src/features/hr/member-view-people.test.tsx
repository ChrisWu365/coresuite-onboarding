import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { ada, detailId as candidateId, detailOf, serve as serveCandidates, serveDetail } from '@/test/candidates'
import { noor, serveEmployees } from '@/test/employees'
import { openEmployee } from '@/test/employee-page'
import { mockApi, renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'
import { depot, serve as serveSites } from '@/test/sites'
import { contractOf } from '@/features/hr/contracts/contract-fixtures'
import { acknowledgementOf } from '@/features/hr/hs-documents/hs-document-fixtures'
import type { SiteAssignment } from '@/features/hr/assignments/assignments-api'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const passport = {
  id: 'doc-1',
  documentTypeId: 2,
  documentTypeCode: 'IdDocs',
  originalFileName: 'passport.pdf',
  sizeBytes: 2048,
  createdAt: '2026-12-02T00:00:00Z',
  updatedAt: '2026-12-02T00:00:00Z',
}
const buttonNames = (root: HTMLElement | Document = document) => within(root as HTMLElement).queryAllByRole('button').map((b) => b.textContent)

describe('AC-31.17 read-only Member view: candidates', () => {
  it('AC-31.15 lists the candidates without New candidate', async () => {
    signInAs('Member')
    serveCandidates([ada])
    renderApp('/app/candidates')

    expect(await screen.findByRole('link', { name: 'Ada Lovelace' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'New candidate' })).toBeNull()
  })

  it('AC-31.15 an empty list offers no Add a candidate button', async () => {
    signInAs('Member')
    serveCandidates([])
    renderApp('/app/candidates')

    expect(await screen.findByText('No candidates yet')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Add a candidate' })).toBeNull()
  })

  it('AC-31.15 the page of a candidate has no decision buttons, no upload and no download for a Member', async () => {
    signInAs('Member')
    serveDetail(detailOf({ status: 'PendingReview', documents: [passport] }))
    renderApp(`/app/candidates/${candidateId}`)

    expect(await screen.findByRole('heading', { name: 'Ada Lovelace' })).toBeTruthy()
    expect(screen.getByText('passport.pdf')).toBeTruthy()
    expect(buttonNames(screen.getByRole('region', { name: 'Actions' }))).toEqual([])
    expect(screen.queryByRole('button', { name: /^Download/ })).toBeNull()
    expect(screen.queryByLabelText('PDF file')).toBeNull()
  })

  it('AC-31.15 approving needs the three permissions for details as well: an Admin sees it, a role without pay rates does not', async () => {
    signInAs('Admin')
    serveDetail(detailOf({ status: 'PendingReview', documents: [passport] }))
    renderApp(`/app/candidates/${candidateId}`)

    expect(await screen.findByRole('button', { name: 'Approve & Generate Contract' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download passport.pdf' })).toBeTruthy()
  })

  it('AC-31.15 a role that manages candidates but cannot read pay rates may close, not approve', async () => {
    signInAs('Admin', permissionsOf.Admin.filter((permission) => permission !== 'pay.read'))
    serveDetail(detailOf({ status: 'PendingReview' }))
    renderApp(`/app/candidates/${candidateId}`)

    expect(await screen.findByRole('button', { name: 'Close candidate' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Approve & Generate Contract' })).toBeNull()
  })

  it('AC-31.15 AC-31.26 activating a worker needs candidates.manage and sensitive_data.read', async () => {
    signInAs('Admin', ['candidates.read', 'candidates.manage', 'sensitive_data.read'])
    serveDetail(detailOf({ status: 'ReadyForActivation' }))
    renderApp(`/app/candidates/${candidateId}`)

    expect(await screen.findByRole('button', { name: 'Activate worker' })).toBeTruthy()
  })
})

describe('AC-31.17 read-only Member view: employees', () => {
  it('AC-31.15 the list asks for the sites of its filter only when the role may read them', async () => {
    signInAs('Member', ['employees.read'])
    serveEmployees([noor])
    renderApp('/app/employees')

    expect(await screen.findByRole('link', { name: 'Noor Khan' })).toBeTruthy()
    expect(vi.mocked(fetch).mock.calls.some((call) => new URL((call[0] as Request).url).pathname === '/api/admin/sites')).toBe(false)
    expect(screen.getByRole('combobox', { name: 'Filter by site' })).toBeTruthy()
  })

  it('AC-31.15 the employee page shows no edit, offboarding, assignment, upload, contract or H&S link action', async () => {
    signInAs('Member')
    const assignment = { id: 'a-1', employeeId: noor.id, siteId: depot.id, siteName: depot.name, roleAtSite: 'Cook', startDate: '2026-01-05', endDate: null, isActive: true }
    await openEmployee(
      { lifecycleStatus: 'Active', assignments: [assignment], documents: [passport] },
      { contracts: [contractOf({ status: 'Sent' })], hs: [acknowledgementOf({ status: 'Pending' })] },
    )

    expect(screen.getByRole('region', { name: 'Contracts' })).toBeTruthy()
    for (const name of ['Edit profile', 'Start offboarding', 'Assign to a site', 'Upload contract', 'Copy new link', 'Email link']) {
      expect(screen.queryByRole('button', { name }), name).toBeNull()
    }
    for (const name of [/^Download/, /^End assignment/, /^Send /, /^Cancel /, /^Upload signed/]) {
      expect(screen.queryByRole('button', { name }), String(name)).toBeNull()
    }
    expect(screen.queryByLabelText('PDF file')).toBeNull()
    // The site name is plain text only for someone who cannot read sites; a Member can, so it is still a link.
    expect(screen.getByRole('link', { name: depot.name })).toBeTruthy()
  })

  it('AC-31.15 without the read permission of contracts and H&S, their cards are not shown and not requested', async () => {
    signInAs('Member', ['employees.read'])
    await openEmployee({}, { contracts: [contractOf()], hs: [acknowledgementOf()] }).then((gets) => {
      expect(gets).toEqual({ hs: 0, contracts: 0 })
    })

    expect(screen.queryByRole('region', { name: 'Contracts' })).toBeNull()
    expect(screen.queryByRole('region', { name: 'H&S documents' })).toBeNull()
    expect(screen.queryByRole('link', { name: 'Candidate record' })).toBeNull()
    expect(screen.getByRole('region', { name: 'Site assignments' })).toBeTruthy()
  })
})

describe('AC-31.17 read-only Member view: sites', () => {
  it('AC-31.15 the sites list has no New site, Edit or Deactivate', async () => {
    signInAs('Member')
    serveSites([depot])
    renderApp('/app/sites')

    expect(await screen.findByRole('link', { name: depot.name })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'New site' })).toBeNull()
    expect(screen.queryByRole('button', { name: `Edit ${depot.name}` })).toBeNull()
    expect(screen.queryByRole('button', { name: `Deactivate ${depot.name}` })).toBeNull()
    expect(screen.queryByRole('columnheader', { name: 'Actions' })).toBeNull()
  })

  const assignment: SiteAssignment = { id: 'a-1', employeeId: noor.id, employeeName: 'Noor Khan', positionTitle: 'Chef', roleAtSite: '', startDate: '2026-12-07', endDate: null, isActive: true }
  function serveSite() {
    mockApi((_method, url) => {
      if (url.pathname === `/api/admin/sites/${depot.id}`) return { status: 200, body: depot }
      return { status: 200, body: [assignment] }
    })
    return () => vi.mocked(fetch).mock.calls.map((call) => new URL((call[0] as Request).url).pathname)
  }

  it('AC-31.15 the site page has no Edit site, Assign employee or End', async () => {
    signInAs('Member')
    serveSite()
    renderApp(`/app/sites/${depot.id}`)

    expect(await screen.findByText('Noor Khan')).toBeTruthy()
    for (const name of ['Edit site', 'Assign employee', 'End assignment of Noor Khan']) expect(screen.queryByRole('button', { name }), name).toBeNull()
  })

  it('AC-31.15 the people of a site need employees.read as well: without it the card and the count are not shown nor requested', async () => {
    signInAs('Member', ['sites.read'])
    const asked = serveSite()
    renderApp(`/app/sites/${depot.id}`)

    await screen.findByRole('heading', { name: depot.name })
    expect(screen.queryByRole('region', { name: 'Assignments' })).toBeNull()
    expect(screen.queryByText('People assigned')).toBeNull()
    expect(asked().some((path) => path.endsWith('/assignments'))).toBe(false)
  })

  it('AC-31.15 an Admin who manages sites but not employees sees Edit site and no assignment actions', async () => {
    signInAs('Admin', ['sites.read', 'sites.manage', 'employees.read'])
    serveSite()
    renderApp(`/app/sites/${depot.id}`)

    expect(await screen.findByRole('button', { name: 'Edit site' })).toBeTruthy()
    await screen.findByText('Noor Khan')
    expect(screen.queryByRole('button', { name: 'Assign employee' })).toBeNull()
  })
})
