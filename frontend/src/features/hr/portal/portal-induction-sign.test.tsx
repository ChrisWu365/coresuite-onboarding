import { fireEvent, screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { readItem } from '@/test/induction'
import { draw, open, setupInductionPage } from '@/test/induction-page'
import { declarationText, noDocumentsDeclarationText } from './portal-induction'

vi.mock('@/auth/userManager')

setupInductionPage()

describe('step 3, the declaration', () => {
  const body = { signedAt: '2026-12-08T01:00:00Z' }
  const done = [{ ...readItem, completed: true, completedAt: '2026-12-08T00:00:00Z' }]
  const declaration = () => screen.getByLabelText<HTMLInputElement>(declarationText)
  const sign = () => screen.getByRole<HTMLButtonElement>('button', { name: 'Sign declaration' })

  it('AC-16.6 keeps the declaration locked until every document is completed', async () => {
    await open()

    expect(screen.getByText('Complete every document above to unlock the declaration.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Sign declaration' })).toBeNull()
  })

  it('AC-48.23 declares that no documents were assigned when there are none', async () => {
    await open({}, [])

    expect(noDocumentsDeclarationText).toBe("No Health and Safety documents were assigned to me. I will follow the site's food safety and hygiene rules.")
    expect(screen.getByLabelText(noDocumentsDeclarationText)).toBeTruthy()
    expect(screen.queryByLabelText(declarationText)).toBeNull()
  })

  it('AC-16.6 shows the exact declaration text and signs only when it is ticked with a signature', async () => {
    await open({}, done)

    expect(declarationText).toBe("I have read and understood the Health and Safety documents above. I will follow them and the site's food safety and hygiene rules.")
    expect(declaration().checked).toBe(false)
    expect(sign().disabled).toBe(true)
    fireEvent.click(declaration())
    expect(sign().disabled).toBe(true)
    draw()
    expect(sign().disabled).toBe(false)
    fireEvent.click(declaration())
    expect(sign().disabled).toBe(true)
  })

  it('AC-16.6 sends the drawn signature and shows the completed page with both downloads', async () => {
    const calls = await open({ inductionSign: () => ({ status: 200, body }) }, done)
    fireEvent.click(declaration())
    draw()

    fireEvent.click(sign())

    expect(await screen.findByRole('heading', { name: 'Your onboarding is complete' })).toBeTruthy()
    expect(calls.find((call) => call.path.endsWith('/induction/sign'))!.body).toEqual({ declarationAccepted: true, drawnSignaturePng: 'QUJD', typedSignature: null })
    expect(screen.getByRole('button', { name: 'Download signed agreement' })).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download signed H&S acknowledgement' })).toBeTruthy()
  })

  it('AC-16.6 sends the typed name, trimmed, with no image', async () => {
    const calls = await open({ inductionSign: () => ({ status: 200, body }) }, done)
    fireEvent.click(declaration())
    fireEvent.click(screen.getByRole('tab', { name: 'Type' }))
    fireEvent.change(screen.getByLabelText('Full legal name'), { target: { value: '  Augusta Lovelace ' } })

    fireEvent.click(sign())

    await screen.findByRole('heading', { name: 'Your onboarding is complete' })
    expect(calls.find((call) => call.path.endsWith('/induction/sign'))!.body).toEqual({ declarationAccepted: true, drawnSignaturePng: null, typedSignature: 'Augusta Lovelace' })
  })

  it('AC-16.9 shows only the declaration and signature when no document is locked', async () => {
    await open({}, [])

    expect(screen.getByText(/No Health and Safety documents were assigned to you/)).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Download document' })).toBeNull()
    // AC-48.23 changed the sentence for a candidate without documents.
    expect(screen.getByLabelText(noDocumentsDeclarationText)).toBeTruthy()
    expect(screen.getByLabelText('Signature drawing area')).toBeTruthy()
  })

  it('AC-16.8 AC-25.10 shows the server field errors and keeps the form', async () => {
    await open({ inductionSign: () => ({ status: 400, body: { title: 'x', errors: { induction: ['Complete every Health and Safety document before signing the declaration.'] } } }) }, done)
    fireEvent.click(declaration())
    draw()

    fireEvent.click(sign())

    expect((await screen.findByRole('alert')).textContent).toBe('Complete every Health and Safety document before signing the declaration.')
    expect(sign().disabled).toBe(false)
  })

  it('AC-16.10 explains a 403 no_induction', async () => {
    await open({ inductionSign: () => ({ status: 403, body: { title: 'x', reason: 'no_induction' } }) }, done)
    fireEvent.click(declaration())
    draw()

    fireEvent.click(sign())

    expect((await screen.findByRole('alert')).textContent).toContain('may already be finished')
  })

  it('AC-16.11 AC-25.10 says nothing was saved on a server error, and signing can be retried', async () => {
    await open({ inductionSign: () => ({ status: 500 }) }, done)
    fireEvent.click(declaration())
    draw()

    fireEvent.click(sign())

    expect((await screen.findByRole('alert')).textContent).toContain('nothing was saved')
    await waitFor(() => expect(sign().disabled).toBe(false))
  })
})
