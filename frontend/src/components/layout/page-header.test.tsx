import { render, screen, within } from '@testing-library/react'
import { expect, it } from 'vitest'
import { PageHeader } from './page-header'

it('AC-21.5 shows the title as the one level-1 heading', () => {
  render(<PageHeader title="Employees" />)

  expect(screen.getByRole('heading', { level: 1, name: 'Employees' })).toBeTruthy()
  expect(screen.queryByRole('navigation', { name: 'Breadcrumb' })).toBeNull()
})

it('AC-21.5 shows the meta and the actions beside the title', () => {
  render(<PageHeader title="Sites" meta={<span>12 sites</span>} actions={<button type="button">New site</button>} />)

  expect(screen.getByText('12 sites')).toBeTruthy()
  expect(screen.getByRole('button', { name: 'New site' })).toBeTruthy()
})

it('AC-21.5 shows the breadcrumb above the title, parents first', () => {
  render(<PageHeader title="Ada Lovelace" breadcrumb={[<a key="1" href="/app/employees">Employees</a>, <span key="2">Ada Lovelace</span>]} />)

  const breadcrumb = within(screen.getByRole('navigation', { name: 'Breadcrumb' }))
  expect(breadcrumb.getByRole('link', { name: 'Employees' }).getAttribute('href')).toBe('/app/employees')
  expect(breadcrumb.getByText('Ada Lovelace')).toBeTruthy()
})

it('AC-21.2 gives the title the one page-title style', () => {
  render(<PageHeader title="Sites" />)

  expect(screen.getByRole('heading', { level: 1 }).className).toContain('text-title')
})
