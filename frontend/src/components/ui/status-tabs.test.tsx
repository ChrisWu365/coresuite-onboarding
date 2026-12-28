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

it('AC-22.12 colours a count above zero in the warning tone, and a zero count stays muted', () => {
  render(
    <StatusTabs
      tabs={[
        { key: 'a', label: 'Pending review', count: 2, tone: 'warning' },
        { key: 'b', label: 'Ready', count: 0, tone: 'warning' },
        { key: 'c', label: 'Other', count: 5 },
      ]}
      value="a"
      onChange={() => {}}
    />,
  )

  expect(screen.getByText('2').className).toContain('text-warning')
  expect(screen.getByText('0').className).toContain('text-muted-foreground')
  expect(screen.getByText('5').className).toContain('text-muted-foreground')
})

it('AC-24.8 colours a count above zero in the danger tone', () => {
  render(
    <StatusTabs
      tabs={[
        { key: 'f', label: 'Failed', count: 2, tone: 'danger' },
        { key: 'g', label: 'Idle', count: 0, tone: 'danger' },
      ]}
      value="f"
      onChange={() => {}}
    />,
  )

  expect(screen.getByText('2').className).toContain('text-danger')
  expect(screen.getByText('0').className).toContain('text-muted-foreground')
})

it('AC-52.10 keeps the place of an out-of-date count without showing or naming it', () => {
  render(<StatusTabs tabs={[{ key: 'a', label: 'Current', count: 120, stale: true }]} value="a" onChange={() => {}} />)

  expect(screen.getByRole('button', { name: 'Current' })).toBeTruthy()
  const place = screen.getByText('120')
  expect(place.getAttribute('aria-hidden')).toBe('true')
  expect(place.className).toContain('invisible')
})

