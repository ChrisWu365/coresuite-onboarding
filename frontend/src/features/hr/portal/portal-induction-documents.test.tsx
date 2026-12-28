import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { inductionOf, quizItem } from '@/test/induction'
import { doc, open, base, setupInductionPage } from '@/test/induction-page'
import { servePortal, token } from '@/test/portal'
import { renderApp } from '@/test/render-app'

vi.mock('@/auth/userManager')

const page = setupInductionPage()

describe('step 3, the documents', () => {
  it('AC-16.1 lists every locked version in the page order, each with its pages and a download', async () => {
    await open()

    expect(screen.getByText('Step 3')).toBeTruthy()
    const titles = screen.getAllByRole('heading', { level: 2 }).map((heading) => heading.textContent)
    expect(titles).toEqual(['Your agreement is signed', 'Chiller safety version 2', 'Fire plan version 1', 'Declaration'])
    expect(await screen.findByLabelText('Chiller safety page 1 of 1')).toBeTruthy()
    expect(await screen.findByLabelText('Fire plan page 1 of 1')).toBeTruthy()
    expect(screen.getAllByRole('button', { name: 'Download document' })).toHaveLength(2)
  })

  it('AC-16.1 downloads a locked document through the candidate link', async () => {
    const saved: string[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })
    const calls = await open()

    fireEvent.click(doc('Chiller safety').getByRole('button', { name: 'Download document' }))

    await waitFor(() => expect(saved).toEqual(['Chiller safety.pdf']))
    expect(calls.at(-1)!.path).toBe(`/api/public/candidates/${token}/induction/v-1/pdf`)
  })

  it('AC-16.1 enables a quiz and a read button only after the end of that document was scrolled to', async () => {
    await open()
    await screen.findByLabelText('Chiller safety page 1 of 1')
    await screen.findByLabelText('Fire plan page 1 of 1')
    expect(doc('Chiller safety').getByRole<HTMLButtonElement>('button', { name: 'Submit answers' }).disabled).toBe(true)
    expect(doc('Chiller safety').getByText('Scroll to the end of the document to unlock its quiz.')).toBeTruthy()
    expect(doc('Fire plan').getByRole<HTMLButtonElement>('button', { name: 'I have read this document' }).disabled).toBe(true)

    page.scrolling.reachEnd('Fire plan')

    await waitFor(() => expect(doc('Fire plan').getByRole<HTMLButtonElement>('button', { name: 'I have read this document' }).disabled).toBe(false))
    expect(doc('Chiller safety').getAllByRole<HTMLInputElement>('radio').every((radio) => radio.matches(':disabled'))).toBe(true)
    page.scrolling.reachEnd('Chiller safety')
    await waitFor(() => expect(doc('Chiller safety').getAllByRole<HTMLInputElement>('radio').every((radio) => !radio.matches(':disabled'))).toBe(true))
  })

  it('AC-16.2 shows each question with its options as one radio group and nothing that marks the right one', async () => {
    await open({}, [quizItem])

    const first = within(screen.getByRole('group', { name: '1. Is the chiller door kept shut?' }))
    expect(first.getAllByRole('radio').map((radio) => radio.parentElement?.textContent)).toEqual(['Yes', 'No'])
    expect(within(screen.getByRole('group', { name: '2. What is the chiller temperature?' })).getAllByRole('radio')).toHaveLength(3)
    expect(document.body.textContent).not.toMatch(/correct option|correctOptionIndex/i)
  })
})

describe('step 3, loading and refusals', () => {
  it('AC-16.10 shows the matching state for a refused induction', async () => {
    servePortal({ ...base(), induction: () => ({ status: 403, body: { title: 'x', reason: 'closed' } }) })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByRole('heading', { name: 'This application is closed' })).toBeTruthy()
  })

  it('shows a retryable error, then the induction', async () => {
    let healthy = false
    servePortal({ ...base(), induction: () => (healthy ? { status: 200, body: inductionOf([]) } : { status: 500 }) })
    renderApp(`/onboard/${token}`)

    expect(await screen.findByText('We could not load your induction. Please try again.')).toBeTruthy()
    healthy = true
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('heading', { name: 'Health & Safety induction' })).toBeTruthy()
  })

  it('AC-14.9 AC-16.1 still offers the signed agreement on step 3, with the not-emailed notice only straight after signing', async () => {
    await open({}, [])

    expect(screen.getByRole('button', { name: 'Download signed agreement' })).toBeTruthy()
    expect(screen.queryByRole('note')).toBeNull()
  })
})
