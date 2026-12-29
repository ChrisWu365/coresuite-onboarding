import { fireEvent, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { emptyOnboarding } from '@/test/onboarding'
import { completeForm, formAt as at, fill, next, portalForm, serveWizard, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'
import { nzToday } from '@/features/hr/shared/nz-today'
import { shiftYears } from '@/features/hr/shared/visa-date'

// Inside the 10 years a visa date may lie ahead (AC-56.4).
const laterDate = shiftYears(nzToday(), 5)

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(fetch).mockReset()
  vi.mocked(getAccessToken).mockResolvedValue(null)
})

const proofFile = (name = 'visa.png') => new File(['x'], name, { type: 'image/png' })
const choose = (file: File) => fireEvent.change(screen.getByLabelText('Proof of right to work'), { target: { files: [file] } })

describe('the right to work step', () => {
  async function open(form = at(['Identity']), extra: Parameters<typeof serveWizard>[1] = {}) {
    const wizard = serveWizard(form, { upload: () => ({ status: 201, body: portalForm.documents }), ...extra })
    renderApp(`/onboard/${token}`)
    await screen.findByLabelText('Right to work status')
    return wizard
  }

  it('AC-10.9 asks for the visa expiry date only for a work or student visa', async () => {
    await open()
    expect(screen.queryByLabelText('Visa expiry date')).toBeNull()
    fill('Right to work status', 'WorkVisa')
    expect(screen.getByLabelText('Visa expiry date')).toBeTruthy()
    fill('Right to work status', 'StudentVisa')
    expect(screen.getByLabelText('Visa expiry date')).toBeTruthy()
    fill('Right to work status', 'NzCitizen')
    expect(screen.queryByLabelText('Visa expiry date')).toBeNull()
  })

  it('AC-10.9 requires a status and, for a visa, a valid expiry date today or later', async () => {
    const wizard = await open()
    choose(proofFile())

    next()
    expect(await screen.findByText('Choose your right to work status.')).toBeTruthy()

    fill('Right to work status', 'WorkVisa')
    next()
    expect(await screen.findByText('Visa expiry date is required.')).toBeTruthy()
    fill('Visa expiry date', '2020-01-01')
    next()
    expect(await screen.findByText('Visa expiry date must be today or later.')).toBeTruthy()
    expect(wizard.saves()).toHaveLength(0)
  })

  it('AC-10.10 requires a proof document when none is uploaded yet', async () => {
    const wizard = await open()
    fill('Right to work status', 'NzCitizen')

    next()

    expect(await screen.findByText('Upload a proof of your right to work.')).toBeTruthy()
    expect(wizard.saves()).toHaveLength(0)
  })

  it('AC-10.10 accepts a camera photo hint, and rejects other file types and files over 10 MB without saving', async () => {
    const wizard = await open()
    fill('Right to work status', 'NzCitizen')
    const input = screen.getByLabelText<HTMLInputElement>('Proof of right to work')
    expect(input.accept).toContain('image/jpeg')
    expect(input.accept).toContain('application/pdf')

    choose(proofFile('notes.txt'))
    next()
    expect(await screen.findByText('Only PDF, JPEG or PNG files are accepted.')).toBeTruthy()

    const big = proofFile('visa.pdf')
    Object.defineProperty(big, 'size', { value: 10 * 1024 * 1024 + 1 })
    choose(big)
    next()
    expect(await screen.findByText('The file must be 10 MB or smaller.')).toBeTruthy()
    expect(wizard.saves()).toHaveLength(0)
  })

  it('AC-10.9 AC-10.10 saves the status, uploads the proof as type RightToWork, then opens the next step', async () => {
    const wizard = await open()
    fill('Right to work status', 'WorkVisa')
    fill('Visa expiry date', laterDate)
    choose(proofFile())
    wizard.state.form = at(['Identity', 'RightToWork'])

    next()

    expect(await screen.findByLabelText('IRD number')).toBeTruthy()
    expect(wizard.saves()[0]!.path).toBe(`/api/public/candidates/${token}/right-to-work`)
    expect(wizard.saves()[0]!.body).toEqual({ status: 'WorkVisa', visaExpiryDate: laterDate })
    const upload = wizard.calls.find((call) => call.path.endsWith('/documents'))!
    expect(upload.method).toBe('POST')
  })

  it('AC-10.9 sends no expiry date for a citizen even if one was typed for a visa before', async () => {
    const wizard = await open()
    fill('Right to work status', 'StudentVisa')
    fill('Visa expiry date', laterDate)
    fill('Right to work status', 'AuCitizen')
    choose(proofFile())

    next()

    await screen.findByLabelText('IRD number')
    expect(wizard.saves()[0]!.body).toEqual({ status: 'AuCitizen', visaExpiryDate: null })
  })

  it('AC-10.10 needs no new file when a proof is already uploaded, and shows its name', async () => {
    const wizard = await open(at(['Identity'], { documents: completeForm.documents, onboarding: { ...emptyOnboarding, workRightsStatus: 'NzResident' } }))

    expect(screen.getByText('visa.pdf')).toBeTruthy()
    expect((screen.getByLabelText<HTMLSelectElement>('Right to work status')).value).toBe('NzResident')
    next()

    await screen.findByLabelText('IRD number')
    expect(wizard.calls.some((call) => call.path.endsWith('/documents'))).toBe(false)
  })

  it('AC-10.10 shows a rejected proof on the file field and does not move on', async () => {
    const wizard = await open(at(['Identity']), {
      upload: () => ({ status: 400, body: { errors: { file: ['The file is not a PDF, JPEG or PNG.'] } } }),
    })
    fill('Right to work status', 'NzCitizen')
    choose(proofFile())

    next()

    expect(await screen.findByText('The file is not a PDF, JPEG or PNG.')).toBeTruthy()
    expect(screen.getByLabelText('Right to work status')).toBeTruthy()
    expect(wizard.saves()).toHaveLength(1)
  })

  it.each(['expired', 'locked'])('AC-10.6 swaps in the state page when the upload gets 403 %s', async (reason) => {
    await open(at(['Identity']), { upload: () => ({ status: 403, body: { reason } }) })
    fill('Right to work status', 'NzCitizen')
    choose(proofFile())

    next()

    expect(await screen.findByRole('heading', { name: /expired|already been submitted/ })).toBeTruthy()
  })
})
