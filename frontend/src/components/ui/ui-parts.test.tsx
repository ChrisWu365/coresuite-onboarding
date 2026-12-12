import { fireEvent, render, screen } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { Alert } from './alert'
import { Button } from './button'
import { Card, CardContent, CardHeader } from './card'
import { EmptyState } from './empty-state'
import { Field } from './field'
import { LoadError } from './load-error'

it('AC-21.4 Card puts its title in an h2 with the actions beside it', () => {
  render(
    <Card>
      <CardHeader title="Assignments" actions={<button type="button">Assign</button>} />
      <CardContent>Body</CardContent>
    </Card>,
  )

  expect(screen.getByRole('heading', { level: 2, name: 'Assignments' })).toBeTruthy()
  expect(screen.getByRole('button', { name: 'Assign' })).toBeTruthy()
  expect(screen.getByText('Body')).toBeTruthy()
})

it('Alert announces danger as an alert and the others as status, with an optional action', () => {
  const { rerender } = render(<Alert tone="danger" title="Failed" action={<button type="button">Retry</button>}>Details</Alert>)
  expect(screen.getByRole('alert').textContent).toContain('Failed')
  expect(screen.getByRole('button', { name: 'Retry' })).toBeTruthy()

  rerender(<Alert tone="warning" title="Heads up" />)
  expect(screen.getByRole('status').textContent).toBe('Heads up')
})

it('AC-21.9 EmptyState shows title, description and action', () => {
  render(<EmptyState title="No sites yet" description="Add the first one." action={<button type="button">Add site</button>} />)

  expect(screen.getByText('No sites yet')).toBeTruthy()
  expect(screen.getByText('Add the first one.')).toBeTruthy()
  expect(screen.getByRole('button', { name: 'Add site' })).toBeTruthy()
})

it('Field shows its value, or "Not provided" when there is none, in both layouts', () => {
  render(
    <dl>
      <Field label="Email">ada@example.com</Field>
      <Field label="Phone" layout="inline" />
    </dl>,
  )

  expect(screen.getByText('Email').tagName).toBe('DT')
  expect(screen.getByText('ada@example.com').tagName).toBe('DD')
  expect(screen.getByText('Not provided')).toBeTruthy()
})

it('AC-21.9 LoadError shows the message as an alert and Retry calls back; without a callback there is no Retry', () => {
  const onRetry = vi.fn()
  const { rerender } = render(<LoadError message="Could not load." onRetry={onRetry} />)

  expect(screen.getByRole('alert').textContent).toBe('Could not load.')
  fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
  expect(onRetry).toHaveBeenCalledTimes(1)

  rerender(<LoadError message="Not found" variant="inline" />)
  expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull()
})

it('AC-21.8 Button defaults to the primary variant and md size', () => {
  render(<Button>Save</Button>)

  const button = screen.getByRole('button', { name: 'Save' })
  expect(button.getAttribute('data-variant')).toBe('primary')
  expect(button.getAttribute('data-size')).toBe('md')
})
