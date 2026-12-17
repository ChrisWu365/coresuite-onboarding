import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { itemOf, portalOf, serve, token } from '@/test/hs-portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const unavailable = () => ({ status: 403, body: { title: 'x', reason: 'unavailable' } })
const title = 'This page is not available right now'

function expectNeutralPage() {
  expect(screen.getByText('Please contact your employer.')).toBeTruthy()
  expect(screen.queryByRole('button')).toBeNull()
  expect(document.body.textContent).not.toMatch(/suspend|payment|billing/i)
}

describe('a company without access, seen from the H&S portal', () => {
  it('AC-29.26 shows the neutral page on the first load', async () => {
    serve({ get: unavailable })

    renderApp(`/hs/${token}`)

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expectNeutralPage()
  })

  it.each([
    ['acknowledging', 'I have read and acknowledge', { ack: unavailable }],
    ['downloading', 'Download PDF', { content: unavailable }],
  ] as const)('AC-37.7 replaces the list when %s is refused', async (_name, button, refused) => {
    serve({ get: () => ({ status: 200, body: portalOf([itemOf()]) }), ...refused })
    renderApp(`/hs/${token}`)

    fireEvent.click(await screen.findByRole('button', { name: button }))

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expectNeutralPage()
  })
})
