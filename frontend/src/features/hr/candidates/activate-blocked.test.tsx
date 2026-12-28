import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { PermissionKey } from '@/api/me-api'
import { getAccessToken } from '@/auth/userManager'
import { detailId as candidateId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'
import { permissionsOf, signInAs } from '@/test/roles'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

const without = (...lacking: PermissionKey[]) => permissionsOf.Admin.filter((permission) => !lacking.includes(permission))
const title = 'You cannot activate this candidate'
const activate = { name: 'Activate worker' }

async function open(permissions: readonly PermissionKey[], candidate: Parameters<typeof detailOf>[0] = { status: 'ReadyForActivation' }) {
  signInAs('Admin', permissions)
  serveDetail(detailOf(candidate))
  renderApp(`/app/candidates/${candidateId}`)
  await screen.findByRole('heading', { name: 'Ada Lovelace' })
}

describe('AC-31.26 a blocked activation names what is missing', () => {
  it('without sensitive_data.read there is no Activate button and the page says why', async () => {
    await open(without('sensitive_data.read'))

    const alert = await screen.findByText(title)
    expect(alert.parentElement!.textContent).toContain(
      'Activating checks the visa expiry date. You do not have access to personal, tax and bank details. Ask a colleague with full access to activate.',
    )
    expect(screen.queryByRole('button', activate)).toBeNull()
  })

  it.each(['health.read', 'pay.read'] as const)('without only %s the button is there and there is no message', async (lacking) => {
    await open(without(lacking))

    expect(await screen.findByRole('button', activate)).toBeTruthy()
    expect(screen.queryByText(title)).toBeNull()
  })

  it('with full access the button is there and there is no message', async () => {
    await open(permissionsOf.Admin)

    expect(await screen.findByRole('button', activate)).toBeTruthy()
    expect(screen.queryByText(title)).toBeNull()
  })

  it('without candidates.manage there is neither button nor message', async () => {
    await open(without('candidates.manage', 'sensitive_data.read'))

    expect(screen.queryByRole('button', activate)).toBeNull()
    expect(screen.queryByText(title)).toBeNull()
  })

  it('a candidate already converted shows no message', async () => {
    await open(without('sensitive_data.read'), { status: 'ReadyForActivation', convertedEmployeeId: 'e1' })

    expect(screen.queryByText(title)).toBeNull()
  })

  it('a candidate not ready for activation shows no message', async () => {
    await open(without('sensitive_data.read'), { status: 'Invited' })

    expect(screen.queryByText(title)).toBeNull()
  })
})
