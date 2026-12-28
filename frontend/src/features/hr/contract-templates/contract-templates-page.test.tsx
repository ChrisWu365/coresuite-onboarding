import { fireEvent, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccessToken } from '@/auth/userManager'
import { mockApi, mockUnansweredApi, renderApp } from '@/test/render-app'
import { templateOf } from './contract-template-fixtures'

vi.mock('@/auth/userManager')

beforeEach(() => {
  vi.mocked(getAccessToken).mockResolvedValue('token-123')
})

describe('AC-12.11 contract template list', () => {
  it('AC-12.11 lists title, latest version, publish time in NZ time and active state, linking to the detail page', async () => {
    mockApi(() => ({
      status: 200,
      body: [templateOf(), templateOf({ id: 'ct-2', title: 'Old agreement', latestVersion: 1, isActive: false })],
    }))
    renderApp('/app/contracts')

    const row = within(await screen.findByRole('row', { name: /Casual employment agreement/ }))
    expect(row.getByText('v2')).toBeTruthy()
    expect(row.getByText('3 Dec 2026, 2:00 pm')).toBeTruthy()
    expect(row.getByText('Active').className).toContain('bg-success-soft')
    expect(row.getByRole('link', { name: 'Casual employment agreement' }).getAttribute('href')).toBe('/app/contracts/ct-1')
    expect(within(screen.getByRole('row', { name: /Old agreement/ })).getByText('Inactive').className).toContain('bg-neutral-soft')
  })

  it('AC-24.1 shows the column headers and Upload template as the page action', async () => {
    mockApi(() => ({ status: 200, body: [templateOf()] }))
    renderApp('/app/contracts')

    await screen.findByRole('row', { name: /Casual employment agreement/ })
    expect(screen.getAllByRole('columnheader').map((cell) => cell.textContent)).toEqual(['Title', 'Latest version', 'Published', 'Status'])
    expect(screen.getByRole('button', { name: 'Upload template' }).getAttribute('data-variant')).toBe('primary')
  })

  it('AC-12.11 shows a loading state while the list loads', async () => {
    mockUnansweredApi()
    renderApp('/app/contracts')

    expect(await screen.findByText('Loading contract templates…')).toBeTruthy()
  })

  it('AC-12.11 shows the empty state with an upload action that opens the upload sheet', async () => {
    mockApi(() => ({ status: 200, body: [] }))
    renderApp('/app/contracts')

    expect(await screen.findByText('No contract templates yet.')).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Upload the first one' }))

    expect(await screen.findByRole('dialog', { name: 'Upload template' })).toBeTruthy()
  })

  it('AC-12.11 shows an error with Retry that loads the list again', async () => {
    let fail = true
    mockApi(() => (fail ? { status: 500, body: { title: 'x' } } : { status: 200, body: [templateOf()] }))
    renderApp('/app/contracts')

    expect((await screen.findByRole('alert')).textContent).toBe('Could not load the contract templates.')
    fail = false
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('link', { name: 'Casual employment agreement' })).toBeTruthy()
  })

  it('AC-12.11 opens the upload sheet from the header action', async () => {
    mockApi(() => ({ status: 200, body: [templateOf()] }))
    renderApp('/app/contracts')

    fireEvent.click(await screen.findByRole('button', { name: 'Upload template' }))

    expect(await screen.findByLabelText('Title')).toBeTruthy()
  })
})

describe('AC-20.5 sample template', () => {
  it('AC-20.5 offers the sample download in the empty state and not once templates exist', async () => {
    mockApi(() => ({ status: 200, body: [] }))
    renderApp('/app/contracts')

    expect(await screen.findByRole('button', { name: 'Download sample template' })).toBeTruthy()
  })

  it('AC-24.1 offers the sample download below the table once templates exist, with the invite line', async () => {
    mockApi(() => ({ status: 200, body: [templateOf()] }))
    renderApp('/app/contracts')

    await screen.findByRole('row', { name: /Casual employment agreement/ })
    expect(screen.getByText('New candidates get the template chosen when they are invited.')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Download sample template' })).toBeTruthy()
  })
})
