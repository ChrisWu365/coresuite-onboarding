import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { SummaryRows } from './summary-rows'

describe('SummaryRows', () => {
  it('AC-25.8 AC-25.12 shows each label with its value as a description list', () => {
    render(
      <SummaryRows
        rows={[
          { label: 'Job role', value: 'Engineer' },
          { label: 'Pay rate', value: '$28.50 per hour' },
        ]}
      />,
    )

    expect(screen.getAllByRole('term').map((term) => term.textContent)).toEqual(['Job role', 'Pay rate'])
    expect(screen.getAllByRole('definition').map((definition) => definition.textContent)).toEqual(['Engineer', '$28.50 per hour'])
  })

  it('AC-25.12 reads Not provided for an empty value', () => {
    render(<SummaryRows rows={[{ label: 'Address', value: null }]} />)
    expect(screen.getByText('Not provided')).toBeTruthy()
  })
})
