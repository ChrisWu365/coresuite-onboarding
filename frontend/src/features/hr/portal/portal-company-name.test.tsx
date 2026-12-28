import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { itemOf, portalOf, serve, token as hsToken } from '@/test/hs-portal'
import { portalForm, servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const header = () => within(screen.getByRole('banner'))
const refusal = (status: number, reason?: string) => () => ({ status, body: { title: 'x', ...(reason && { reason }) } })

describe('AC-34.21 the company name at the top of the candidate portal', () => {
  it('names the company in the header next to CoreSuite', async () => {
    servePortal({ get: () => ({ status: 200, body: { ...portalForm, companyName: 'Harbour Crew' } }) })
    renderApp(`/onboard/${token}`)

    await screen.findByRole('heading', { name: 'Complete your details' })
    expect(header().getByText('Harbour Crew')).toBeTruthy()
    expect(header().getByText('CoreSuite')).toBeTruthy()
  })

  it('names no company when the response carries none', async () => {
    servePortal({ get: () => ({ status: 200, body: { ...portalForm, companyName: null } }) })
    renderApp(`/onboard/${token}`)

    await screen.findByRole('heading', { name: 'Complete your details' })
    expect(header().getByText('CoreSuite')).toBeTruthy()
    expect(screen.queryByText('Harbour Crew')).toBeNull()
  })

  it.each([
    ['unknown', refusal(404)],
    ['expired', refusal(403, 'expired')],
    ['unavailable', refusal(403, 'unavailable')],
  ])('names no company on a link that is %s', async (_name, get) => {
    servePortal({ get })
    renderApp(`/onboard/${token}`)

    await screen.findByRole('heading', { level: 1 })
    expect(header().queryByText('Harbour Crew')).toBeNull()
    expect(header().getAllByText(/./).map((node) => node.textContent)).toEqual(['C', 'CoreSuite', 'Secure link'])
  })
})

describe('AC-34.21 the company name at the top of the H&S portal', () => {
  it('names the company in the header', async () => {
    serve({ get: () => ({ status: 200, body: { ...portalOf([itemOf()]), companyName: 'Harbour Crew' } }) })
    renderApp(`/hs/${hsToken}`)

    await screen.findByRole('heading', { name: 'Hello Ada' })
    expect(header().getByText('Harbour Crew')).toBeTruthy()
  })

  it('names no company when the response carries none', async () => {
    serve({ get: () => ({ status: 200, body: portalOf([itemOf()]) }) })
    renderApp(`/hs/${hsToken}`)

    await screen.findByRole('heading', { name: 'Hello Ada' })
    expect(header().getAllByText(/./).map((node) => node.textContent)).toEqual(['C', 'CoreSuite', 'Secure link'])
  })

  it.each([
    ['unknown', refusal(404)],
    ['expired', refusal(403, 'expired')],
    ['unavailable', refusal(403, 'unavailable')],
  ])('names no company on a link that is %s', async (_name, get) => {
    serve({ get })
    renderApp(`/hs/${hsToken}`)

    await screen.findByRole('heading', { level: 1 })
    expect(header().getAllByText(/./).map((node) => node.textContent)).toEqual(['C', 'CoreSuite', 'Secure link'])
  })
})
