import { fireEvent, screen, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { contractOf } from '@/features/hr/contracts/contract-fixtures'
import { acknowledgementOf } from '@/features/hr/hs-documents/hs-document-fixtures'
import { detailId } from '@/test/employees'
import { openEmployee as open } from '@/test/employee-page'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})
afterEach(() => vi.restoreAllMocks())


describe('employee header', () => {
  it('AC-22.5 shows identity, status, position, start date, contacts, sites and the actions, with no tabs', async () => {
    await open({
      lifecycleStatus: 'Active',
      assignments: [
        { id: 'a-1', employeeId: detailId, siteId: 's-1', siteName: 'Auckland Depot', roleAtSite: 'Cook', startDate: '2026-01-05', endDate: null, isActive: true },
        { id: 'a-2', employeeId: detailId, siteId: 's-2', siteName: 'Quay Kitchen', roleAtSite: 'Cook', startDate: '2026-01-05', endDate: '2026-02-01', isActive: false },
      ],
    })

    const header = within(screen.getByRole('heading', { name: 'Noor Khan', level: 1 }).closest('section')!)
    expect(header.getByText('NK')).toBeTruthy()
    expect(header.getByText('Active')).toBeTruthy()
    expect(header.getByText('Chef')).toBeTruthy()
    expect(header.getByText('3 Dec 2026')).toBeTruthy()
    expect(header.getByRole('link', { name: 'Candidate record' }).getAttribute('href')).toBe('/app/candidates/33333333-3333-4333-8333-333333333333')
    expect(header.getByText('021 555 0100')).toBeTruthy()
    expect(header.getByText('noor@example.com')).toBeTruthy()
    // Only the active assignment is a site chip.
    expect(header.getByText('Auckland Depot').getAttribute('data-slot')).toBe('chip')
    expect(header.queryByText('Quay Kitchen')).toBeNull()
    expect(header.getByRole('button', { name: 'Start offboarding' })).toBeTruthy()
    expect(header.getByRole('button', { name: 'Edit profile' }).getAttribute('data-variant')).toBe('primary')
    expect(screen.queryByRole('tab')).toBeNull()
    expect(within(screen.getByRole('navigation', { name: 'Breadcrumb' })).getByRole('link', { name: 'Employees' }).getAttribute('href')).toBe('/app/employees')
  })

  it('AC-22.5 says "Not assigned" in the warning colour when there is no active site, and flags a missing phone', async () => {
    await open({ assignments: [], phone: null })

    const header = within(screen.getByRole('heading', { name: 'Noor Khan', level: 1 }).closest('section')!)
    expect(header.getByText('Not assigned').className).toContain('text-warning')
    expect(header.getByText('Not provided')).toBeTruthy()
  })

  it('AC-22.5 offers Complete offboarding while offboarding is in progress', async () => {
    await open({ lifecycleStatus: 'OffboardingInProgress' })
    expect(screen.getByRole('button', { name: 'Complete offboarding' })).toBeTruthy()
  })
})

describe('rehire links', () => {
  const link = { id: 'emp-other', fullName: 'Noor Khan (earlier)', startDate: '2026-01-05', endDate: '2026-11-30' }

  it('AC-26.6 a rehired employee links to the earlier record', async () => {
    await open({ rehireOf: link })

    expect(screen.getByRole('link', { name: 'Rehire of Noor Khan (earlier)' }).getAttribute('href')).toBe('/app/employees/emp-other')
    expect(screen.queryByText(/Rehired as/)).toBeNull()
  })

  it('AC-26.6 an earlier record links to the newer one', async () => {
    await open({ rehiredAs: { ...link, fullName: 'Noor Khan (new)' } })

    expect(screen.getByRole('link', { name: 'Rehired as Noor Khan (new)' }).getAttribute('href')).toBe('/app/employees/emp-other')
    expect(screen.queryByText(/Rehire of/)).toBeNull()
  })

  it('AC-26.6 an employee with no rehire has neither link', async () => {
    await open({ rehireOf: null, rehiredAs: null })

    expect(screen.queryByText(/Rehire/)).toBeNull()
  })
})

describe('employee detail columns', () => {
  it('AC-22.7 puts the operational records in the main column and the reference panels in the side column', async () => {
    await open({ payroll: null })

    const order = screen
      .getAllByRole('region')
      .map((region) => region.getAttribute('aria-label'))
      .filter((name) => ['Site assignments', 'Contracts', 'H&S documents', 'Personal details', 'Emergency contact', 'Payroll & right to work'].includes(name ?? ''))
    expect(order).toEqual(['Site assignments', 'Contracts', 'H&S documents', 'Personal details', 'Emergency contact', 'Payroll & right to work'])

    const main = screen.getByRole('region', { name: 'Contracts' }).parentElement!
    const side = screen.getByRole('region', { name: 'Personal details' }).parentElement!
    expect(main.contains(screen.getByRole('region', { name: 'H&S documents' }))).toBe(true)
    expect(main.contains(screen.getByRole('region', { name: 'Site assignments' }))).toBe(true)
    expect(main.contains(screen.getByRole('button', { name: 'Upload' }))).toBe(true)
    expect(side.contains(screen.getByRole('region', { name: 'Payroll & right to work' }))).toBe(true)
    // An empty history shows its empty state in the side column, and no list.
    expect(screen.queryByRole('list', { name: 'History' })).toBeNull()
    expect(side.contains(screen.getByText('No history yet.'))).toBe(true)
    // The columns wrap, so the side column follows the main one on a narrow screen.
    expect(main.parentElement!.className).toContain('flex-wrap')
  })

  it('AC-22.7 shows the personal details and the emergency contact with their values', async () => {
    await open()

    const personal = within(screen.getByRole('region', { name: 'Personal details' }))
    expect(personal.getByText('•• ••• 1990')).toBeTruthy() // AC-28.2
    expect(personal.getByText('•••, Auckland')).toBeTruthy()
    fireEvent.click(personal.getByRole('button', { name: 'Show personal details' }))
    expect(await personal.findByText('2 Apr 1990')).toBeTruthy()
    expect(personal.getByText('1 Queen Street, Auckland')).toBeTruthy()
    fireEvent.click(personal.getByRole('button', { name: 'Hide personal details' }))
    expect(personal.getByText('•• ••• 1990')).toBeTruthy()
    const emergency = within(screen.getByRole('region', { name: 'Emergency contact' }))
    expect(emergency.getByText('Charles Babbage')).toBeTruthy()
    expect(emergency.getByText('Friend')).toBeTruthy()
    expect(emergency.getByText('021 555 0199')).toBeTruthy()
  })

  it('AC-22.7 keeps the offboarding dates and notes visible once offboarding has started', async () => {
    await open({ lifecycleStatus: 'OffboardingInProgress', offboardingDate: '2026-12-20', offboardingNotes: 'Moving away' })

    const card = within(screen.getByRole('region', { name: 'Offboarding' }))
    expect(card.getByText('20 Dec 2026')).toBeTruthy()
    expect(card.getByText('Moving away')).toBeTruthy()
  })

  it('AC-22.7 AC-56.1 shows the payroll values read-only and offers only Edit for the right to work', async () => {
    await open({
      payroll: {
        workRightsStatus: 'NzCitizen',
        visaExpiryMasked: null,
        visaExpired: false,
        visaExpiresSoon: false,
        irdNumberMasked: '••••••850',
        taxCodeProvided: true,
        kiwiSaverProvided: true,
        bankAccountMasked: '••-••••-•••••23-00',
      },
    })

    const card = within(screen.getByRole('region', { name: 'Payroll & right to work' }))
    expect(card.getByText('Read-only')).toBeTruthy()
    expect(card.getByText('••••••850')).toBeTruthy() // AC-28.2
    fireEvent.click(card.getByRole('button', { name: 'Show tax and bank details' }))
    expect(await card.findByText('049091850')).toBeTruthy()
    expect(card.getByText('New Zealand citizen')).toBeTruthy()
    expect(card.queryByRole('textbox')).toBeNull()
    expect(card.getAllByRole('button').every((button) => /^(Show|Hide) |^Edit right to work$/.test(button.getAttribute('aria-label') ?? ''))).toBe(true)
    const taxAndBank = within(card.getByRole('region', { name: 'Tax and bank' }))
    expect(taxAndBank.getAllByRole('button').every((button) => /^(Show|Hide) /.test(button.getAttribute('aria-label') ?? ''))).toBe(true) // read-only: only reveal toggles
  })
})

describe('outstanding alert on the employee page', () => {
  it('AC-22.6 AC-47.22 names the one outstanding H&S document and leads to the card with the link actions', async () => {
    await open({}, { hs: [acknowledgementOf({ id: 'a-1', title: 'Fire safety', version: 3 }), acknowledgementOf({ id: 'a-2', title: 'Old', isSuperseded: true })] })

    const alert = within(await screen.findByRole('status', { name: 'Outstanding' }))
    expect(alert.getByText('Fire safety v3 is waiting for acknowledgement')).toBeTruthy()

    // The link buttons are in the card only; the alert leads there.
    expect(alert.queryByRole('button')).toBeNull()
    fireEvent.click(alert.getByRole('link', { name: 'Go to H&S documents' }))
    expect(document.activeElement).toBe(screen.getByRole('region', { name: 'H&S documents' }))
    expect(screen.getAllByRole('button', { name: 'Copy new link' })).toHaveLength(1)
  })

  it('AC-22.6 counts several outstanding items, a Sent contract included', async () => {
    await open(
      {},
      {
        hs: [acknowledgementOf({ id: 'a-1', title: 'Fire safety' }), acknowledgementOf({ id: 'a-2', title: 'Manual handling' })],
        contracts: [contractOf({ status: 'Sent' }), contractOf({ id: 'c-2', status: 'Signed' })],
      },
    )

    expect(await screen.findByText('2 H&S documents and 1 contract are waiting')).toBeTruthy()
  })

  it('AC-22.6 names a Sent contract and has no H&S link action for it alone', async () => {
    await open({}, { contracts: [contractOf({ title: 'Casual agreement', status: 'Sent' })] })

    const alert = within(await screen.findByRole('status', { name: 'Outstanding' }))
    expect(alert.getByText('Casual agreement is waiting for signature')).toBeTruthy()
    expect(alert.queryByRole('button')).toBeNull()
  })

  it('AC-22.6 shows no alert when nothing is outstanding, and reads each list only once', async () => {
    const gets = await open({}, { hs: [acknowledgementOf({ status: 'Acknowledged' })], contracts: [contractOf({ status: 'Signed' })] })

    await screen.findByRole('row', { name: /Fire safety/ })
    expect(screen.queryByRole('status', { name: 'Outstanding' })).toBeNull()
    // The alert and the cards share one query each (same keys): no extra request.
    expect(gets).toEqual({ hs: 1, contracts: 1 })
  })
})

describe('H&S card header', () => {
  it('AC-22.8 shows "<n> of <m> outstanding", leaving superseded rows out', async () => {
    await open(
      {},
      {
        hs: [
          acknowledgementOf({ id: 'a-1', title: 'A' }),
          acknowledgementOf({ id: 'a-2', title: 'B', status: 'Acknowledged' }),
          acknowledgementOf({ id: 'a-3', title: 'C', isSuperseded: true }),
        ],
      },
    )

    const card = within(await screen.findByRole('region', { name: 'H&S documents' }))
    expect(await card.findByText('1 of 2 outstanding')).toBeTruthy()
  })

  it('AC-22.8 shows no count when nothing is outstanding', async () => {
    await open({}, { hs: [acknowledgementOf({ status: 'Acknowledged' })] })

    const card = within(await screen.findByRole('region', { name: 'H&S documents' }))
    await card.findByRole('row', { name: /Fire safety/ })
    expect(card.queryByText(/outstanding/)).toBeNull()
  })
})
