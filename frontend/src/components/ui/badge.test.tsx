import { render, screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { Badge, type Tone } from './badge'

const tones: [Tone, string, string, string][] = [
  ['success', 'text-success', 'bg-success-soft', 'border-success-border'],
  ['warning', 'text-warning', 'bg-warning-soft', 'border-warning-border'],
  ['danger', 'text-danger', 'bg-danger-soft', 'border-danger-border'],
  ['info', 'text-info', 'bg-info-soft', 'border-info-border'],
  ['neutral', 'text-neutral', 'bg-neutral-soft', 'border-neutral-border'],
]

it.each(tones)('the %s tone uses its token colours and shows the text', (tone, text, soft, border) => {
  render(<Badge tone={tone}>Label</Badge>)

  const badge = screen.getByText('Label')
  expect(badge.className).toContain(text)
  expect(badge.className).toContain(soft)
  expect(badge.className).toContain(border)
  expect(badge.getAttribute('data-tone')).toBe(tone)
})

it('defaults to the neutral tone', () => {
  render(<Badge>Ended</Badge>)

  expect(screen.getByText('Ended').getAttribute('data-tone')).toBe('neutral')
})
