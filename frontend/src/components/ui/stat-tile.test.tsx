import { render, screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { LatestTag } from '@/features/hr/shared/latest-tag'
import { StatTile } from './stat-tile'

it('AC-24.5 StatTile shows the label above the value and colours a warning value', () => {
  const { rerender } = render(<StatTile label="Pending" value={4} tone="warning" />)
  expect(screen.getByText('Pending').nextElementSibling?.textContent).toBe('4')
  expect(screen.getByText('4').className).toContain('text-warning')

  rerender(<StatTile label="Acknowledged" value={9} />)
  expect(screen.getByText('9').className).not.toContain('text-warning')
  expect(screen.getByText('9').className).toContain('tabular-nums')
})

it('AC-24.2 LatestTag reads "Latest"', () => {
  render(<LatestTag />)
  expect(screen.getByText('Latest')).toBeTruthy()
})
