import { render, screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { Avatar, initialsOf } from './avatar'

it('AC-22.3 takes the first letters of the first and last word of a name', () => {
  expect(initialsOf('Aroha Ngata')).toBe('AN')
  expect(initialsOf('  mary  ann   smith ')).toBe('MS')
  expect(initialsOf('Cher')).toBe('C')
  expect(initialsOf('')).toBe('')
})

it('AC-22.5 is decorative in two sizes: the name is always written beside it', () => {
  const { rerender } = render(<Avatar name="Aroha Ngata" />)
  const avatar = screen.getByText('AN')
  expect(avatar.getAttribute('aria-hidden')).toBe('true')
  expect(avatar.className).toContain('size-7')

  rerender(<Avatar name="Aroha Ngata" size="lg" />)
  expect(screen.getByText('AN').className).toContain('size-[52px]')
})
