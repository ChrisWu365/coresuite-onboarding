import { fireEvent, render, screen } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { Pager } from './pager'

const button = (name: string) => screen.getByRole<HTMLButtonElement>('button', { name })

it('AC-52.1 announces the range and ignores Previous on the first and Next on the last page', () => {
  const onPage = vi.fn()
  render(<Pager page={1} pageSize={50} total={30} onPage={onPage} />)

  expect(screen.getByRole('status').textContent).toBe('Showing 1–30 of 30')
  for (const name of ['Previous', 'Next']) {
    expect(button(name).getAttribute('aria-disabled')).toBe('true')
    expect(button(name).disabled).toBe(false)
    fireEvent.click(button(name))
  }
  expect(onPage).not.toHaveBeenCalled()
})

it.each([{ loading: true }, { disabled: true }])('AC-52.10 ignores both buttons while %o', (state) => {
  const onPage = vi.fn()
  render(<Pager page={2} pageSize={50} total={120} onPage={onPage} {...state} />)

  fireEvent.click(button('Previous'))
  fireEvent.click(button('Next'))
  expect(button('Next').getAttribute('aria-disabled')).toBe('true')
  expect(onPage).not.toHaveBeenCalled()
})
