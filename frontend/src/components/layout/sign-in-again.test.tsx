import { fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { reloadPage } from './page-load'
import { SignInAgain } from './sign-in-again'

vi.mock('@/auth/userManager')
vi.mock('./page-load')

afterEach(() => {
  window.history.replaceState(null, '', '/')
  vi.clearAllMocks()
})

const renderAt = (address: string) => {
  window.history.replaceState(null, '', address)
  render(<SignInAgain>Sign in again</SignInAgain>)
  return screen.getByRole('link', { name: 'Sign in again' })
}

describe('SignInAgain', () => {
  it.each(['/app/sites?x=1#notes', '/app/sites'])('AC-45.16 loads %s afresh, also an address a plain link would only scroll to', (address) => {
    const link = renderAt(address)

    const followed = fireEvent.click(link)

    expect(link.getAttribute('href')).toBe(address)
    expect(followed).toBe(false)
    expect(reloadPage).toHaveBeenCalledOnce()
  })

  it('AC-45.16 has the current filters when a middle click opens a new tab, which sends no click event', () => {
    const link = renderAt('/app/candidates?status=Draft')
    window.history.replaceState(null, '', '/app/candidates?status=PendingReview')

    fireEvent.pointerDown(link, { button: 1 })

    expect(link.getAttribute('href')).toBe('/app/candidates?status=PendingReview')
    expect(reloadPage).not.toHaveBeenCalled()
  })

  it('AC-45.16 keeps the filters chosen after the link was drawn, also for a new tab', () => {
    const link = renderAt('/app/candidates?status=Draft')
    window.history.replaceState(null, '', '/app/candidates?status=PendingReview')

    fireEvent.click(link, { ctrlKey: true })

    expect(link.getAttribute('href')).toBe('/app/candidates?status=PendingReview')
    expect(reloadPage).not.toHaveBeenCalled()
  })
})
