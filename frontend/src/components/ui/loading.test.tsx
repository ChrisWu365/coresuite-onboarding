import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { Loading } from './loading'

describe('Loading', () => {
  it('AC-21.9 shows "Loading…" with page-sized padding by default', () => {
    render(<Loading />)
    expect(screen.getByText('Loading…').className).toContain('p-12')
  })

  it('AC-21.9 shows the given text, without the padding when compact', () => {
    render(<Loading compact>Loading sites…</Loading>)
    expect(screen.getByText('Loading sites…').className).not.toContain('p-12')
  })
})
