import { screen, waitFor, fireEvent } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { quizItem } from '@/test/induction'
import { open, setupInductionPage } from '@/test/induction-page'
import { openPdf } from './pdf-render'

vi.mock('@/auth/userManager')
vi.mock('./pdf-render')

const page = setupInductionPage()
const radios = () => screen.getAllByRole<HTMLInputElement>('radio')
const renderPage = vi.fn()

describe('step 3, the end-of-document gate when the viewer fails', () => {
  it('AC-16.1 unlocks the quiz when the PDF arrived but cannot be rendered: the download stays', async () => {
    vi.mocked(openPdf).mockRejectedValue(new Error('bad pdf'))
    await open({}, [quizItem])

    expect(await screen.findByText(/We could not show the document on this page/)).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download document' })).toBeTruthy()
    await waitFor(() => expect(radios().every((radio) => !radio.matches(':disabled'))).toBe(true))
  })

  it('AC-16.1 keeps the quiz locked when the PDF download fails, and a retry that works still waits for the scroll', async () => {
    let healthy = false
    vi.mocked(openPdf).mockResolvedValue({ numPages: 1, renderPage, destroy: vi.fn() })
    await open({ inductionPdf: () => (healthy ? { status: 200, body: 'pdf' } : { status: 500 }) }, [quizItem])

    expect(await screen.findByText(/We could not show the document on this page/)).toBeTruthy()
    expect(radios().every((radio) => radio.matches(':disabled'))).toBe(true)

    healthy = true
    fireEvent.click(screen.getByRole('button', { name: 'Show document again' }))
    await screen.findByLabelText('Chiller safety page 1 of 1')
    expect(radios().every((radio) => radio.matches(':disabled'))).toBe(true)

    page.scrolling.reachEnd('Chiller safety')
    await waitFor(() => expect(radios().every((radio) => !radio.matches(':disabled'))).toBe(true))
  })
})
