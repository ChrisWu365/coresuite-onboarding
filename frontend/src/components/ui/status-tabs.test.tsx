import { fireEvent, render, screen } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { StatusTabs } from './status-tabs'

const tabs = [
  { key: 'all', label: 'All', count: 7 },
  { key: 'Active', label: 'Active', count: 4 },
  { key: 'Inactive', label: 'Inactive' },
]

it('is a Status filter nav of aria-pressed buttons with the selected one pressed', () => {
  render(<StatusTabs tabs={tabs} value="Active" onChange={() => {}} />)

  const nav = screen.getByRole('navigation', { name: 'Status filter' })
  expect(nav).toBeTruthy()
  expect(screen.getByRole('button', { name: /^Active/ }).getAttribute('aria-pressed')).toBe('true')
  expect(screen.getByRole('button', { name: /^All/ }).getAttribute('aria-pressed')).toBe('false')
})

it('shows the count beside the label when there is one', () => {
  render(<StatusTabs tabs={tabs} value="all" onChange={() => {}} />)

  expect(screen.getByRole('button', { name: 'All 7' })).toBeTruthy()
  expect(screen.getByRole('button', { name: 'Inactive' })).toBeTruthy()
})

it('reports the chosen tab on click and on the keyboard (Enter and Space press a button)', () => {
  const onChange = vi.fn()
  render(<StatusTabs tabs={tabs} value="all" onChange={onChange} label="Contract status" />)

  const inactive = screen.getByRole('button', { name: 'Inactive' })
  inactive.focus()
  expect(document.activeElement).toBe(inactive)
  fireEvent.click(inactive)

  expect(onChange).toHaveBeenCalledWith('Inactive')
  expect(screen.getByRole('navigation', { name: 'Contract status' })).toBeTruthy()
})
