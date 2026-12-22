import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { company, dialogClosed, fieldProblem, harbour, openDialog, refusal, servePlatform } from '@/test/platform'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const card = async () => within((await screen.findByRole('heading', { name: 'Email settings' })).closest('section')!)
const path = '/api/platform/tenants/t-harbour/reply-to'
const withReply = company('t-harbour', 'Harbour Crew', { replyTo: 'office@harbourcrew.example.com' })
const openChange = () => openDialog('Change', 'Change reply-to address')

describe('platform email settings', () => {
  it('AC-34.20 says there is no reply-to address when none is set', async () => {
    servePlatform({ companies: [harbour] })
    renderApp('/platform/t-harbour')

    expect((await card()).getByText('None: replies are not delivered anywhere')).toBeTruthy()
  })

  it('AC-34.20 sets the address with the loaded version, and shows it', async () => {
    const api = servePlatform({ companies: [harbour] })
    renderApp('/platform/t-harbour')
    await card()
    const dialog = await openChange()

    expect(dialog.queryByRole('button', { name: 'Clear address' })).toBeNull()
    fireEvent.change(dialog.getByLabelText('Reply-to address (optional)'), { target: { value: 'not-an-email' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))
    expect(await dialog.findByText('Enter a valid email address.')).toBeTruthy()
    expect(api.writes()).toEqual([])

    fireEvent.change(dialog.getByLabelText('Reply-to address (optional)'), { target: { value: ' office@harbourcrew.example.com ' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Reply-to address saved')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'PUT', path, body: { replyTo: 'office@harbourcrew.example.com', version: 1 } }])
    await dialogClosed()
    expect((await card()).getByText('office@harbourcrew.example.com')).toBeTruthy()
  })

  it('AC-34.20 clears the address with "Clear address", and an empty field also clears it', async () => {
    const api = servePlatform({ companies: [withReply] })
    renderApp('/platform/t-harbour')
    expect((await card()).getByText('office@harbourcrew.example.com')).toBeTruthy()
    const dialog = await openChange()

    expect(dialog.getByLabelText<HTMLInputElement>('Reply-to address (optional)').value).toBe('office@harbourcrew.example.com')
    fireEvent.click(dialog.getByRole('button', { name: 'Clear address' }))

    expect(await screen.findByText('Reply-to address cleared')).toBeTruthy()
    expect(api.writes()).toEqual([{ method: 'PUT', path, body: { replyTo: null, version: 1 } }])
    expect((await card()).getByText('None: replies are not delivered anywhere')).toBeTruthy()

    const again = await openChange()
    fireEvent.click(again.getByRole('button', { name: 'Save' }))
    await dialogClosed()
    expect(api.writes()[1]?.body).toEqual({ replyTo: null, version: 2 })
  })

  it('AC-34.20 shows the address the server refuses under the field', async () => {
    servePlatform({ companies: [harbour], writes: { [`PUT ${path}`]: fieldProblem({ replyTo: ['Enter a valid email address.'] }) } })
    renderApp('/platform/t-harbour')
    await card()
    const dialog = await openChange()

    fireEvent.change(dialog.getByLabelText('Reply-to address (optional)'), { target: { value: 'a@b.co' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    expect(await dialog.findByText('Enter a valid email address.')).toBeTruthy()
  })

  it('AC-34.20 offers Reload when someone else changed the company (409 tenant_stale), as the rename does', async () => {
    servePlatform({ companies: [harbour], writes: { [`PUT ${path}`]: refusal(409, 'tenant_stale') } })
    renderApp('/platform/t-harbour')
    await card()
    const dialog = await openChange()

    fireEvent.change(dialog.getByLabelText('Reply-to address (optional)'), { target: { value: 'office@harbourcrew.example.com' } })
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('This company was changed by someone else')).toBeTruthy()
    await dialogClosed()
  })
})
