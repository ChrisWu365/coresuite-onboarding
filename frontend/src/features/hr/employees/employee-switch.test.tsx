import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { detailId, employeeDetailOf } from '@/test/employees'
import { mockApi, renderApp } from '@/test/render-app'
import { choose, payroll, save } from '@/test/right-to-work'
import { sensitiveReply } from '@/test/sensitive'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const otherId = '20000000-0000-4000-8000-0000000000b2'
const masked = payroll({ irdNumberMasked: '•••-•••-789', workRightsStatus: 'NzCitizen', visaExpiryMasked: null })
const first = employeeDetailOf({ payroll: masked, dateOfBirthMasked: '•• ••• 1990', rehiredAs: { id: otherId, fullName: 'Ben Second', startDate: null, endDate: null } })
const second = employeeDetailOf({
  id: otherId,
  fullName: 'Ben Second',
  payroll: masked,
  dateOfBirthMasked: '•• ••• 1985',
  rehireOf: { id: detailId, fullName: 'Noor Khan', startDate: null, endDate: null },
})

const heading = (name: string) => screen.findByRole('heading', { name })
const follow = async (link: string, name: string) => {
  fireEvent.click(await screen.findByRole('link', { name: link }))
  await heading(name)
}
const payrollCard = () => within(screen.getByRole('region', { name: 'Payroll & right to work' }))

/** Opens both records once, so later moves between them are served from the cache with the page still mounted. */
async function openBoth() {
  mockApi((method, url, body) => {
    const sensitive = sensitiveReply(method, url, body)
    if (sensitive) return sensitive
    if (url.pathname.endsWith('/right-to-work')) return { status: 409, body: { errors: { version: ['Changed.'] } } }
    if (url.pathname === `/api/admin/employees/${detailId}`) return { status: 200, body: first }
    if (url.pathname === `/api/admin/employees/${otherId}`) return { status: 200, body: second }
    return { status: 200, body: [] }
  })
  const router = renderApp(`/app/employees/${detailId}`)
  await heading('Noor Khan')
  await follow('Rehired as Ben Second', 'Ben Second')
  await follow('Rehire of Noor Khan', 'Noor Khan')
  return router
}

const editOn = async () => {
  fireEvent.click(payrollCard().getByRole('button', { name: 'Edit right to work' }))
  return within(await screen.findByRole('dialog', { name: 'Edit right to work' }))
}

describe('moving between two cached employees', () => {
  it('AC-56.9 does not carry the "changed after you opened the page" message to the other employee', async () => {
    await openBoth()
    const dialog = await editOn()
    choose(dialog, 'AuCitizen')
    save(dialog)
    expect(await screen.findByText('This employee was changed after you opened the page')).toBeTruthy()

    await follow('Rehired as Ben Second', 'Ben Second')

    expect(screen.queryByText('This employee was changed after you opened the page')).toBeNull()
  })

  it('closes the Edit right to work dialog on browser Back', async () => {
    const router = await openBoth()
    await follow('Rehired as Ben Second', 'Ben Second')
    await editOn()

    router.history.back()
    await screen.findByRole('heading', { name: 'Noor Khan', hidden: true })

    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('closes the Edit profile sheet on browser Back', async () => {
    const router = await openBoth()
    await follow('Rehired as Ben Second', 'Ben Second')
    fireEvent.click(screen.getByRole('button', { name: 'Edit profile' }))
    await screen.findByRole('dialog', { name: 'Edit profile' })

    router.history.back()
    await screen.findByRole('heading', { name: 'Noor Khan', hidden: true })

    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('AC-41.2 shows tax, bank and personal details of the other employee masked', async () => {
    await openBoth()
    fireEvent.click(payrollCard().getByRole('button', { name: 'Show tax and bank details' }))
    expect(await screen.findByText('049091850')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Show personal details' }))
    expect(await screen.findByText('1 Queen Street, Auckland')).toBeTruthy()

    await follow('Rehired as Ben Second', 'Ben Second')

    await waitFor(() => expect(screen.queryByText('049091850')).toBeNull())
    expect(screen.queryByText('1 Queen Street, Auckland')).toBeNull()
  })
})
