import { fireEvent, render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { Button } from '@/components/ui/button'
import { PortalCard, PortalFailed, PortalLoading, PortalState } from './portal-states'

describe('portal states', () => {
  it('AC-25.2 PortalCard is a bordered 12 px card without a shadow, with a heading of the chosen level', () => {
    const { container } = render(
      <>
        <PortalCard title="First">body</PortalCard>
        <PortalCard title="Second" level={2}>
          body
        </PortalCard>
      </>,
    )

    expect(screen.getByRole('heading', { level: 1, name: 'First' })).toBeTruthy()
    expect(screen.getByRole('heading', { level: 2, name: 'Second' })).toBeTruthy()
    const card = container.querySelector('section')!
    expect(card.className).toContain('border-border')
    expect(card.className).toContain('rounded-[12px]')
    expect(card.className).not.toContain('shadow')
  })

  it.each(['warning', 'danger', 'success', 'neutral'] as const)('AC-25.11 PortalState shows a 44 px round %s icon, the title, the text and the action', (tone) => {
    const { container } = render(
      <PortalState tone={tone} title="A title" action={<Button size="lg">Do it</Button>}>
        Some text
      </PortalState>,
    )

    expect(screen.getByRole('heading', { name: 'A title' })).toBeTruthy()
    expect(screen.getByText('Some text')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Do it' })).toBeTruthy()
    const icon = container.querySelector(`[data-tone="${tone}"]`)!
    expect(icon.className).toContain('size-11')
    expect(icon.className).toContain('rounded-full')
  })

  it('AC-25.11 PortalFailed is a danger state with an alert and a Try again action', () => {
    const retry = vi.fn()
    const { container } = render(<PortalFailed onRetry={retry} />)

    expect(screen.getByRole('heading', { name: 'Something went wrong' })).toBeTruthy()
    expect(screen.getByRole('alert').textContent).toBe('We could not load your form. Please try again.')
    expect(container.querySelector('[data-tone="danger"]')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
    expect(retry).toHaveBeenCalledTimes(1)
  })

  it('PortalLoading announces Loading…', () => {
    render(<PortalLoading />)
    expect(screen.getByRole('status').textContent).toBe('Loading…')
  })

  it('AC-25.2 the large button is 48 px high', () => {
    render(<Button size="lg">Next</Button>)
    const button = screen.getByRole('button', { name: 'Next' })
    expect(button.className).toContain('h-12')
    expect(button.getAttribute('data-size')).toBe('lg')
  })
})
