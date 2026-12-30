import { focusManager } from '@tanstack/react-query'
import { act, fireEvent, screen, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { acknowledgementOf } from '@/features/hr/hs-documents/hs-document-fixtures'
import { detailId, employeeDetailOf } from '@/test/employees'
import { openEmployee } from '@/test/employee-page'
import { mockApi, renderApp } from '@/test/render-app'
import { signInLimited } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})
afterEach(() => focusManager.setFocused(undefined))

const limitedDetail = {
  withheld: ['Personal', 'Records'] as ('Personal' | 'Records')[],
  candidateId: null,
  payroll: null,
  dateOfBirthMasked: null,
  addressMasked: null,
}

describe('AC-55.16 the page of a person for a limited member', () => {
  it('AC-55.16 leaves out the records and says that they are hidden', async () => {
    signInLimited()
    await openEmployee(limitedDetail, { hs: [acknowledgementOf()] })

    expect(screen.getByText('Documents, history, right to work and payroll are hidden, because you see only the people at your sites.')).toBeTruthy()
    for (const name of ['Documents', 'History', 'Payroll & right to work', 'Offboarding']) {
      expect(screen.queryByRole('region', { name })).toBeNull()
    }
    expect(screen.queryByText('Imported from a spreadsheet')).toBeNull()
    expect(screen.getByRole('region', { name: 'Emergency contact' }).textContent).toContain('Charles Babbage')
  })

  it('AC-55.17 shows no alert about a passed last day, which only HR can act on', async () => {
    signInLimited()
    await openEmployee({ ...limitedDetail, lifecycleStatus: 'OffboardingInProgress', offboardingDate: '2020-01-01' })

    expect(screen.queryByText('The last day has passed')).toBeNull()
  })

  it('AC-55.27 says from when the phone and emergency contact show, never "Not provided"', async () => {
    signInLimited()
    await openEmployee({
      ...limitedDetail,
      withheld: ['Personal', 'Records', 'Contact'],
      contactFrom: '2027-01-12',
      phone: null,
      emergencyContactName: null,
      emergencyContactPhone: null,
      emergencyContactRelationship: null,
    })

    expect(screen.getByText('From 12 Jan 2027')).toBeTruthy()
    const card = screen.getByRole('region', { name: 'Emergency contact' })
    expect(card.textContent).toContain('Phone and emergency contact show from the first day at your site, 12 Jan 2027.')
    expect(screen.queryByText('Not provided')).toBeNull()
  })

  it('AC-55.11 AC-55.25 emails an H&S link but offers no copy', async () => {
    signInLimited()
    await openEmployee(limitedDetail, { hs: [acknowledgementOf()] })

    const card = within(screen.getByRole('region', { name: 'H&S documents' }))
    expect(card.getByRole('button', { name: 'Email link' })).toBeTruthy()
    expect(card.queryByRole('button', { name: 'Copy new link' })).toBeNull()
  })

  it('AC-55.18 AC-55.25 a person who is no longer at a site of the member does not stay on screen', async () => {
    signInLimited()
    let gone = false
    mockApi((_method, url) => {
      if (url.pathname === `/api/admin/employees/${detailId}`) {
        return gone ? { status: 404, body: { title: 'Not found', status: 404 } } : { status: 200, body: employeeDetailOf(limitedDetail) }
      }
      return { status: 200, body: [] }
    })
    renderApp(`/app/employees/${detailId}`)
    await screen.findByRole('heading', { name: 'Noor Khan', level: 1 })

    gone = true
    act(() => {
      focusManager.setFocused(false)
      focusManager.setFocused(true)
    })

    expect(await screen.findByText('Employee not found')).toBeTruthy()
    expect(screen.queryByText('Noor Khan')).toBeNull()
  })
})

const hsDocument = {
  id: 'hs-1',
  title: 'Site safety rules',
  description: '',
  isMandatory: true,
  isActive: true,
  currentVersion: 2,
  pendingCount: 1,
  acknowledgedCount: 0,
  createdAt: '2026-12-01T00:00:00Z',
  updatedAt: '2026-12-01T00:00:00Z',
}

describe('AC-55.11 H&S documents for a limited member', () => {
  const serve = (list: unknown[]) =>
    mockApi((_method, url) => {
      if (url.pathname === '/api/admin/hs-documents') return { status: 200, body: list }
      if (url.pathname === '/api/admin/hs-documents/hs-1') return { status: 200, body: { document: hsDocument, versions: [] } }
      return { status: 200, body: [] }
    })

  it.each([[[hsDocument]], [[]]])('AC-55.11 AC-55.25 the list offers no upload (%#)', async (list) => {
    signInLimited()
    serve(list)
    renderApp('/app/hs-documents')

    expect(await screen.findByText(list.length ? hsDocument.title : 'No H&S documents yet.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /Upload/ })).toBeNull()
  })

  it('AC-55.11 AC-55.25 one document can be assigned to own people, not changed', async () => {
    signInLimited()
    serve([hsDocument])
    renderApp('/app/hs-documents/hs-1')

    fireEvent.click(await screen.findByRole('button', { name: 'Assign' }))
    expect(screen.getByRole('radio', { name: 'All eligible employees at your sites' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: /Publish new version|Deactivate|Reactivate/, hidden: true })).toBeNull()
  })
})
