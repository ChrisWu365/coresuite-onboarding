import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { coastal, company, kauri, owners, refusal, servePlatform, summit } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const ownerCard = () => within(screen.getByRole('heading', { name: 'Owner' }).closest('section')!)

describe('owner card', () => {
  it('AC-34.8 invites the first owner by email: validation first, then the address is sent and the invitation shows as pending', async () => {
    const api = servePlatform({ companies: [company('t-new', 'Totara Staffing', { status: 'Trial', activeMembers: 0, owner: owners.none })] })
    renderApp('/platform/t-new')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    expect(card.getByText(/You can invite only the first owner/)).toBeTruthy()
    expect(card.getByText('They get an email with a link that works for 7 days.')).toBeTruthy()
    fireEvent.click(card.getByRole('button', { name: 'Send invitation' }))
    expect(await card.findByText('Enter an email address.')).toBeTruthy()
    fireEvent.change(card.getByLabelText('Owner email'), { target: { value: 'not-an-email' } })
    fireEvent.click(card.getByRole('button', { name: 'Send invitation' }))
    expect(await card.findByText('Enter a valid email address.')).toBeTruthy()
    expect(api.writes()).toEqual([])

    fireEvent.change(card.getByLabelText('Owner email'), { target: { value: ' mere.tipene@example.com ' } })
    fireEvent.click(card.getByRole('button', { name: 'Send invitation' }))

    expect(await screen.findByText('Invitation sent')).toBeTruthy()
    expect(screen.getByText('The email with the link went to the owner. It works for 7 days.')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'POST', path: '/api/platform/tenants/t-new/owner-invitation', body: { email: 'mere.tipene@example.com' } }])
    expect(await ownerCard().findByText('mere.tipene@example.com')).toBeTruthy()
    expect(ownerCard().getByText('Invitation expires 26 Dec 2026')).toBeTruthy()
    expect(screen.queryByText(/https?:\/\//)).toBeNull()
  })

  it('AC-34.8 says the email failed and that nothing was saved, so the same address can be sent again', async () => {
    const path = 'POST /api/platform/tenants/t-new/owner-invitation'
    servePlatform({
      companies: [company('t-new', 'Totara Staffing', { status: 'Trial', owner: owners.none })],
      writes: { [path]: { status: 502, body: { title: 'Bad Gateway', status: 502, detail: 'Resend refused the access key. Check RESEND_API_KEY on the server.' } } },
    })
    renderApp('/platform/t-new')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    fireEvent.change(card.getByLabelText('Owner email'), { target: { value: 'mere.tipene@example.com' } })
    fireEvent.click(card.getByRole('button', { name: 'Send invitation' }))

    expect(await card.findByText('The invitation email could not be sent')).toBeTruthy()
    expect(card.getByText('Resend refused the access key. Check RESEND_API_KEY on the server. Nothing was saved.')).toBeTruthy()
    expect(card.getByLabelText<HTMLInputElement>('Owner email').value).toBe('mere.tipene@example.com')
    expect(card.queryByText('Invitation expires 26 Dec 2026')).toBeNull()
    expect(screen.queryByText('Invitation sent')).toBeNull()
  })

  it('AC-34.8 puts the address the server refuses under the field', async () => {
    servePlatform({
      companies: [company('t-new', 'Totara Staffing', { status: 'Trial', owner: owners.none })],
      writes: { 'POST /api/platform/tenants/t-new/owner-invitation': { status: 400, body: { title: 'Invalid', status: 400, errors: { email: ['Enter a valid email address.'] } } } },
    })
    renderApp('/platform/t-new')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    fireEvent.change(card.getByLabelText('Owner email'), { target: { value: 'a@b.co' } })
    fireEvent.click(card.getByRole('button', { name: 'Send invitation' }))

    expect(await card.findByText('Enter a valid email address.')).toBeTruthy()
  })

  it('AC-34.26 reads the company again when an owner exists meanwhile (409 owner_exists), and then offers no invitation', async () => {
    const api = servePlatform({
      companies: [company('t-new', 'Totara Staffing', { status: 'Trial', owner: owners.none })],
      writes: { 'POST /api/platform/tenants/t-new/owner-invitation': refusal(409, 'owner_exists', { status: ['This company already has an owner.'] }) },
    })
    renderApp('/platform/t-new')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)
    api.store.set('t-new', company('t-new', 'Totara Staffing', { status: 'Trial', owner: owners.hasOwner }))

    fireEvent.change(card.getByLabelText('Owner email'), { target: { value: 'mere.tipene@example.com' } })
    fireEvent.click(card.getByRole('button', { name: 'Send invitation' }))

    expect(await screen.findByText('This company has an owner. Its owners invite and manage members.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Send invitation' })).toBeNull()
  })

  it('AC-34.26 shows the pending invitation with its email and expiry day, and resends or revokes it', async () => {
    servePlatform()
    renderApp('/platform/t-kauri')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    expect(card.getByText('aroha.parata@example.com')).toBeTruthy()
    expect(card.getByText('Invitation expires 26 Dec 2026')).toBeTruthy()
    expect(card.queryByRole('button', { name: 'Send invitation' })).toBeNull()
    expect(card.getByRole('button', { name: 'Resend' })).toBeTruthy()
    expect(card.getByRole('button', { name: 'Revoke' })).toBeTruthy()
  })

  it('AC-34.26 shows "Expired" for an expired invitation, which can still be resent', async () => {
    const api = servePlatform({ companies: [{ ...kauri, owner: owners.pending({ expired: true }) }] })
    renderApp('/platform/t-kauri')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    expect(card.getByText('Expired').getAttribute('data-tone')).toBe('danger')
    expect(card.queryByText(/Invitation expires/)).toBeNull()
    fireEvent.click(card.getByRole('button', { name: 'Resend' }))

    expect(await screen.findByText('Invitation resent')).toBeTruthy()
    expect(screen.getByText('The earlier link stops working. The new one lasts 7 days.')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'POST', path: '/api/platform/tenants/t-kauri/owner-invitation/resend', body: undefined }])
    expect(await ownerCard().findByText('Invitation expires 30 Dec 2026')).toBeTruthy()
  })

  it('AC-34.26 says so when a resend fails to send the email', async () => {
    servePlatform({ writes: { 'POST /api/platform/tenants/t-kauri/owner-invitation/resend': { status: 502, body: { title: 'Bad Gateway', status: 502, detail: 'Resend refused the access key. Check RESEND_API_KEY on the server.' } } } })
    renderApp('/platform/t-kauri')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    fireEvent.click(card.getByRole('button', { name: 'Resend' }))

    expect(await card.findByText('The invitation email could not be sent')).toBeTruthy()
    expect(screen.queryByText('Invitation resent')).toBeNull()
  })

  it('AC-34.26 revokes after a confirmation: Cancel keeps it, Revoke invitation removes it and offers a new invitation', async () => {
    const api = servePlatform()
    renderApp('/platform/t-kauri')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    fireEvent.click(card.getByRole('button', { name: 'Revoke' }))
    const dialog = within(await screen.findByRole('dialog', { name: 'Revoke invitation' }))
    expect(dialog.getByText(/Revoke the invitation for aroha.parata@example.com\?/)).toBeTruthy()
    fireEvent.click(dialog.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes()).toEqual([])

    fireEvent.click(card.getByRole('button', { name: 'Revoke' }))
    fireEvent.click(within(await screen.findByRole('dialog', { name: 'Revoke invitation' })).getByRole('button', { name: 'Revoke invitation' }))

    expect(await screen.findByText('Invitation revoked')).toBeTruthy()
    expect(screen.getByText('The link in the email no longer works. You can invite the owner again.')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'DELETE', path: '/api/platform/tenants/t-kauri/owner-invitation', body: undefined }])
    expect(await ownerCard().findByRole('button', { name: 'Send invitation' })).toBeTruthy()
  })

  it('AC-34.26 keeps a refusal of the revoke inside its dialog', async () => {
    servePlatform({ writes: { 'DELETE /api/platform/tenants/t-kauri/owner-invitation': refusal(409, 'owner_exists', { status: ['This company already has an owner.'] }) } })
    renderApp('/platform/t-kauri')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    fireEvent.click(card.getByRole('button', { name: 'Revoke' }))
    fireEvent.click(within(await screen.findByRole('dialog', { name: 'Revoke invitation' })).getByRole('button', { name: 'Revoke invitation' }))

    expect(await screen.findByText('This company already has an owner.')).toBeTruthy()
    expect(screen.getByRole('dialog', { name: 'Revoke invitation' })).toBeTruthy()
  })

  it('AC-34.26 shows that the company has an owner and offers no first-owner invitation, resend or revoke (AC-34.17 adds the replacement)', async () => {
    servePlatform()
    renderApp('/platform/t-harbour')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    expect(card.getByText('This company has an owner. Its owners invite and manage members.')).toBeTruthy()
    expect(card.getAllByRole('button').map((button) => button.textContent)).toEqual(['Invite a replacement owner'])
    expect(card.queryByLabelText('Owner email')).toBeNull()
  })

  it('AC-34.26 explains that a suspended company takes no invitation, and offers none', async () => {
    servePlatform({ companies: [{ ...summit, owner: owners.none }] })
    renderApp('/platform/t-summit')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    expect(card.getByText('Reactivate the company before inviting its owner.')).toBeTruthy()
    expect(card.queryByRole('button')).toBeNull()
  })

  it('AC-34.26 explains that an expired company takes no invitation, and offers none', async () => {
    servePlatform({ companies: [coastal] })
    renderApp('/platform/t-coastal')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    expect(card.getByText('Its last day has passed. Change the last day before inviting its owner.')).toBeTruthy()
    expect(card.queryByRole('button')).toBeNull()
  })

  it('AC-34.26 offers no resend or revoke on a blocked company, though it shows the invitation', async () => {
    servePlatform({ companies: [{ ...summit, owner: owners.pending() }] })
    renderApp('/platform/t-summit')
    const card = await screen.findByRole('heading', { name: 'Owner' }).then(ownerCard)

    expect(card.getByText('aroha.parata@example.com')).toBeTruthy()
    expect(card.queryByRole('button')).toBeNull()
  })
})
