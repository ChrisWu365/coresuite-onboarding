import { fireEvent } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { fill, submit } from '@/test/candidate-form'
import { casualTemplate, issuedLink, openNewCandidate, retiredTemplate, serve, standardTemplate } from '@/test/candidates'
import { emptyBody } from '@/test/paged'
import { mockApi, renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('AC-13.1 the contract agreement settings', () => {
  it('AC-13.1 offers the active templates only, defaults to the most recently changed and sends the review switch', async () => {
    const api = serve([], () => ({ status: 201, body: issuedLink }))
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()

    const select = await sheet.findByLabelText<HTMLSelectElement>('Contract template')
    expect(Array.from(select.options).map((option) => option.textContent)).toEqual([
      'Most recently changed (Standard agreement)',
      'Standard agreement (version 2)',
      'Casual agreement (version 1)',
    ])
    expect(select.value).toBe('')
    expect(sheet.getByLabelText<HTMLInputElement>('Review the details before the agreement is generated').checked).toBe(false)

    fill(sheet)
    fireEvent.change(select, { target: { value: casualTemplate.id } })
    fireEvent.click(sheet.getByLabelText('Review the details before the agreement is generated'))
    submit(sheet)

    expect(await sheet.findByLabelText('Submission link')).toBeTruthy()
    expect(api.writes()[0]!.body).toMatchObject({
      startDate: '2026-12-14',
      requireReviewBeforeContract: true,
      contractTemplateId: casualTemplate.id,
    })
  })

  it('AC-13.4 requires a valid start date in the browser', async () => {
    const api = serve([])
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()
    await sheet.findByLabelText('Contract template')

    fill(sheet, { start: '' })
    submit(sheet)
    expect(await sheet.findByText('Start date is required.')).toBeTruthy()
    expect(api.writes()).toHaveLength(0)

  })

  it('AC-13.4 shows the server answer for a start date in the past under the field', async () => {
    serve([], () => ({ status: 400, body: { status: 400, title: 'Validation failed', errors: { startDate: ['Start date cannot be in the past.'] } } }))
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()
    await sheet.findByLabelText('Contract template')

    fill(sheet)
    submit(sheet)

    expect(await sheet.findByText('Start date cannot be in the past.')).toBeTruthy()
  })

  it('AC-13.3 shows the server refusal for an inactive template on the form', async () => {
    serve([], () => ({ status: 409, body: { status: 409, title: 'Conflict', errors: { contractTemplateId: ['The contract template is not active.'] } } }))
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()
    await sheet.findByLabelText('Contract template')

    fill(sheet)
    submit(sheet)

    expect(await sheet.findByText('The contract template is not active.')).toBeTruthy()
  })

  it('AC-13.3 says there is no active template and explains what to do', async () => {
    serve([], () => ({ status: 201, body: issuedLink }), undefined, [retiredTemplate])
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()

    expect((await sheet.findByText(/There is no active contract template/)).getAttribute('role')).toBe('alert')
    expect(sheet.queryByLabelText('Contract template')).toBeNull()
  })

  it('shows the template list failure with a Retry that recovers', async () => {
    let healthy = false
    mockApi((method, url) => {
      if (url.pathname === '/api/admin/contract-templates') return healthy ? { status: 200, body: [standardTemplate] } : { status: 500 }
      return { status: 200, body: method === 'GET' ? emptyBody(url.pathname) : issuedLink }
    })
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()

    expect((await sheet.findByText('Could not load the contract templates.'))).toBeTruthy()
    healthy = true
    fireEvent.click(sheet.getByRole('button', { name: 'Retry' }))

    expect(await sheet.findByLabelText('Contract template')).toBeTruthy()
  })

  it('shows the loading state while the templates load', async () => {
    serve([])
    renderApp('/app/candidates')
    const sheet = await openNewCandidate()

    expect(sheet.getByText('Loading the contract templates…')).toBeTruthy()
    await sheet.findByLabelText('Contract template')
  })
})
