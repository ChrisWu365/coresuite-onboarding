import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken, signIn } from '@/auth/userManager'
import { type Reply, itemOf, portalOf, serve, token } from '@/test/hs-portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
  vi.mocked(signIn).mockReset()
})

const open = () => renderApp(`/hs/${token}`)

describe('AC-05.15 blocked links', () => {
  it.each([
    [404, undefined, 'This link is not valid'],
    [403, { reason: 'expired' }, 'This link has expired, ask HR for a new one'],
    [403, { reason: 'locked' }, 'This link is no longer active'],
  ])('shows the matching message for %i %j and nothing about the documents', async (status, body, title) => {
    serve({ get: () => ({ status, body }) })

    open()

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expect(screen.queryByText(/Fire safety/)).toBeNull()
    expect(screen.queryByRole('complementary')).toBeNull()
  })

  it('shows the too-many-attempts message on 429', async () => {
    serve({ get: () => ({ status: 429, body: { title: 'Too Many Requests' } }) })

    open()

    expect((await screen.findByRole('alert')).textContent).toBe('Too many attempts. Please wait a minute and try again.')
  })

  it('does not treat an unrecognised 403 as a block', async () => {
    serve({ get: () => ({ status: 403, body: { reason: 'other' } }) })
    open()
    expect(await screen.findByText('Something went wrong')).toBeTruthy()
  })
})

describe('items that disappear', () => {
  it('AC-05.20 tells the employee the list was refreshed after a 409 superseded', async () => {
    let listed = [itemOf()]
    serve({ get: () => ({ status: 200, body: portalOf(listed) }), ack: () => ({ status: 409, body: { errors: { status: ['superseded'] } } }) })
    open()
    const button = await screen.findByRole('button', { name: 'I have read and acknowledge' })

    listed = [itemOf({ id: 'a-3', version: 3 })]
    fireEvent.click(button)

    expect((await screen.findByRole('status')).textContent).toBe('This document has been updated. The list has been refreshed.')
    expect(await screen.findByRole('heading', { name: / v3$/ })).toBeTruthy()
  })

  it('AC-05.15 shows "This link is not valid" when the PDF is gone and the refreshed list is 404 too', async () => {
    let listed: Reply = { status: 200, body: portalOf([itemOf()]) }
    serve({ get: () => listed, content: () => ({ status: 404 }) })
    open()
    const button = await screen.findByRole('button', { name: 'Download PDF' })

    listed = { status: 404 }
    fireEvent.click(button)

    expect(await screen.findByRole('heading', { name: 'This link is not valid' })).toBeTruthy()
  })
})
