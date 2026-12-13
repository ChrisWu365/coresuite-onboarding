import { screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { quizItem, readItem } from '@/test/induction'
import { doc, open, setupInductionPage } from '@/test/induction-page'

vi.mock('@/auth/userManager')

setupInductionPage()

describe('AC-25.9 the induction page', () => {
  it('AC-25.9 has the heading outside a card, the success banner, document cards and a locked declaration', async () => {
    await open()

    expect(screen.getByText('Step 3')).toBeTruthy()
    const heading = screen.getByRole('heading', { level: 1, name: 'Health & Safety induction' })
    expect(heading.closest('section')).toBeNull()
    const banner = screen.getByRole('region', { name: 'Your agreement is signed' })
    expect(within(banner).getByRole('button', { name: 'Download signed agreement' })).toBeTruthy()
    expect(screen.queryByText(/could not email you/)).toBeNull()
    const declaration = within(screen.getByRole('region', { name: 'Declaration' }))
    expect(declaration.getByText('Complete every document above to unlock the declaration.')).toBeTruthy()
    expect(declaration.queryByRole('button')).toBeNull()
  })

  it('AC-25.9 shows each quiz option as a 44 px tile', async () => {
    await open()

    const option = doc('Chiller safety').getAllByRole('radio', { name: 'Yes' })[0]!
    expect(option.closest('label')!.className).toContain('min-h-11')
  })

  it('AC-25.9 shows a Completed success badge and only the download once a document is completed', async () => {
    await open({}, [{ ...quizItem, completed: true }, readItem])

    const done = doc('Chiller safety')
    expect(done.getByText('Completed').closest('[data-slot="badge"]')!.getAttribute('data-tone')).toBe('success')
    expect(done.getByRole('button', { name: 'Download document' })).toBeTruthy()
    expect(done.queryByRole('form')).toBeNull()
    expect(done.queryByRole('group')).toBeNull()
    expect(doc('Fire plan').queryByText('Completed')).toBeNull()
  })
})
