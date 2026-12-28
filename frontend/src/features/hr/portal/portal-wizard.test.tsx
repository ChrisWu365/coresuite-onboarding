import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { completeForm, fillIdentity, next, portalForm, serveWizard, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const stepText = () => screen.getByText(/^Step \d of 5:/).textContent

describe('opening the wizard', () => {
  it('AC-10.4 shows one step with an indicator, starting at the first for a new link', async () => {
    serveWizard(portalForm)
    renderApp(`/onboard/${token}`)

    expect(await screen.findByLabelText('Legal first name')).toBeTruthy()
    expect(stepText()).toBe('Step 1 of 5: Your details')
    expect(screen.getByRole('navigation', { name: 'Progress' })).toBeTruthy()
    expect(screen.queryByLabelText('Right to work status')).toBeNull()
    expect(screen.queryByRole('button', { name: 'Back' })).toBeNull()
  })

  it.each([
    [['Identity'], 'Step 2 of 5: Right to work'],
    [['Identity', 'RightToWork'], 'Step 3 of 5: Tax and bank'],
    [['Identity', 'Health'], 'Step 2 of 5: Right to work'],
    [['Identity', 'RightToWork', 'TaxAndBank', 'Health'], 'Step 5 of 5: Review and submit'],
  ] as const)('AC-10.4 opens at the first incomplete step for %j', async (completedSteps, expected) => {
    serveWizard({ ...completeForm, completedSteps: [...completedSteps] })
    renderApp(`/onboard/${token}`)

    await screen.findByText(/^Step \d of 5:/)
    expect(stepText()).toBe(expected)
  })

  it('AC-10.3 opens a candidate created before the wizard at the first step, with the invite mobile pre-filled', async () => {
    serveWizard({ ...portalForm, phone: '021 555 0123' })
    renderApp(`/onboard/${token}`)

    expect((await screen.findByLabelText<HTMLInputElement>('Mobile phone')).value).toBe('021 555 0123')
    expect(screen.getByLabelText<HTMLInputElement>('Legal first name').value).toBe('')
  })

  it('AC-10.5 shows the saved answers again after a reload', async () => {
    serveWizard({ ...completeForm, completedSteps: [] })
    renderApp(`/onboard/${token}`)

    expect((await screen.findByLabelText<HTMLInputElement>('Legal last name')).value).toBe('Lovelace')
    expect(screen.getByLabelText<HTMLInputElement>('Legal middle name (optional)').value).toBe('Ada')
  })
})

describe('the identity step', () => {
  it('AC-10.5 does not save an invalid step and shows each invalid field', async () => {
    const wizard = serveWizard(portalForm)
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Legal first name')

    next()

    expect(await screen.findByText('Legal first name is required.')).toBeTruthy()
    for (const message of [
      'Legal last name is required.',
      'Date of birth is required.',
      'Address is required.',
      'Mobile phone is required.',
      'Emergency contact name is required.',
      'Emergency contact relationship is required.',
      'Emergency contact phone is required.',
    ]) {
      expect(screen.getByText(message)).toBeTruthy()
    }
    expect(wizard.saves()).toHaveLength(0)
    expect(stepText()).toBe('Step 1 of 5: Your details')
  })

  it('AC-10.5 saves the step on Next, then opens the next one without reading the form again', async () => {
    const wizard = serveWizard(portalForm)
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Legal first name')
    fillIdentity()

    wizard.state.form = { ...portalForm, completedSteps: ['Identity'] }
    next()

    expect(await screen.findByLabelText('Right to work status')).toBeTruthy()
    expect(stepText()).toBe('Step 2 of 5: Right to work')
    expect(wizard.saves()).toHaveLength(1)
    expect(wizard.saves()[0]!.path).toBe(`/api/public/candidates/${token}/identity`)
    expect(wizard.saves()[0]!.body).toEqual({
      legalFirstName: 'Augusta',
      legalMiddleName: null,
      legalLastName: 'Lovelace',
      dateOfBirth: '1990-04-02',
      address: '1 Queen Street',
      phone: '021 555 0100',
      emergencyContactName: 'Charles Babbage',
      emergencyContactRelationship: 'Friend',
      emergencyContactPhone: '021 555 0199',
    })
    // The rate limit is 30 requests a minute: only Back and the review read the saved answers again.
    expect(wizard.calls.filter((call) => call.method === 'GET')).toHaveLength(1)
  })

  it('AC-10.8 shows the server messages on the fields it names and stays on the step', async () => {
    const wizard = serveWizard(portalForm, {
      step: () => ({ status: 400, body: { errors: { legalFirstName: ['Legal first name is too long.'], phone: ['Phone is not valid.'] } } }),
    })
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Legal first name')
    fillIdentity()

    next()

    const error = await screen.findByText('Legal first name is too long.')
    expect(error.id).toBe(screen.getByLabelText('Legal first name').getAttribute('aria-describedby'))
    expect(screen.getByText('Phone is not valid.')).toBeTruthy()
    expect(stepText()).toBe('Step 1 of 5: Your details')
    expect(wizard.saves()).toHaveLength(1)
  })

  it('AC-02.38 shows the fixed too-many-attempts message when a step save gets 429, and not the server detail', async () => {
    serveWizard(portalForm, { step: () => ({ status: 429, body: { title: 'Too Many Requests', detail: 'Rate limit exceeded for this client.' } }) })
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Legal first name')
    fillIdentity()

    next()

    expect((await screen.findByRole('alert')).textContent).toBe('Too many attempts. Please wait a minute and try again.')
    expect(screen.queryByText(/Rate limit exceeded/)).toBeNull()
    expect(stepText()).toBe('Step 1 of 5: Your details')
  })

  it('shows a form-level message when the failure names no field', async () => {
    serveWizard(portalForm, { step: () => ({ status: 500 }) })
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Legal first name')
    fillIdentity()

    next()

    expect((await screen.findByRole('alert')).textContent).toBe('The action failed. Please try again.')
    expect(screen.getByLabelText<HTMLInputElement>('Legal first name').value).toBe('Augusta')
  })

  it('AC-10.5 reads the saved answers again when going Back after a save', async () => {
    const wizard = serveWizard(portalForm)
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Legal first name')
    fillIdentity({ 'Legal first name': 'Changed' })
    wizard.state.form = { ...portalForm, onboarding: { ...portalForm.onboarding, legalFirstName: 'Changed' }, completedSteps: ['Identity'] }
    next()
    await screen.findByLabelText('Right to work status')

    fireEvent.click(screen.getByRole('button', { name: 'Back' }))

    expect((await screen.findByLabelText<HTMLInputElement>('Legal first name')).value).toBe('Changed')
    expect(wizard.calls.filter((call) => call.method === 'GET')).toHaveLength(2)
  })

  it('AC-10.5 goes Back without saving and without reading again when nothing was saved', async () => {
    const wizard = serveWizard({ ...completeForm, completedSteps: ['Identity'] })
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Right to work status')

    fireEvent.click(screen.getByRole('button', { name: 'Back' }))

    expect((await screen.findByLabelText<HTMLInputElement>('Legal first name')).value).toBe('Augusta')
    expect(wizard.saves()).toHaveLength(0)
    expect(wizard.calls.filter((call) => call.method === 'GET')).toHaveLength(1)
  })
})

describe('a link that stops working', () => {
  it.each([
    [403, 'expired', 'Link expired for your security'],
    [403, 'locked', 'Your details have already been submitted'],
    [404, undefined, 'This link is not valid'],
  ])('AC-10.6 swaps in the state page when saving a step gets %s %s', async (status, reason, title) => {
    serveWizard(portalForm, { step: () => ({ status, body: { title: 'x', reason } }) })
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Legal first name')
    fillIdentity()

    next()

    expect(await screen.findByRole('heading', { name: title })).toBeTruthy()
    expect(screen.queryByLabelText('Legal first name')).toBeNull()
  })
})
