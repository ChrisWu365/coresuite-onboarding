import { fireEvent, render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { EmployeeOutstandingAlert, outstandingItems, outstandingTitle } from './employee-outstanding-alert'

const hs = (title: string, over: Partial<Parameters<typeof outstandingItems>[0][number]> = {}) => ({ title, version: 3, status: 'Pending', isSuperseded: false, ...over })

describe('outstanding items', () => {
  it('AC-22.6 counts a Pending, not superseded acknowledgement and a Sent contract, and nothing else', () => {
    const items = outstandingItems(
      [hs('Induction'), hs('Old', { isSuperseded: true }), hs('Done', { status: 'Acknowledged' })],
      [
        { title: 'Agreement', status: 'Sent' },
        { title: 'Signed one', status: 'Signed' },
        { title: 'Draft one', status: 'Draft' },
      ],
    )
    expect(items).toEqual([
      { kind: 'hs', title: 'Induction v3' },
      { kind: 'contract', title: 'Agreement' },
    ])
  })

  it('AC-22.6 names one item and counts several', () => {
    expect(outstandingTitle([{ kind: 'hs', title: 'Induction v3' }])).toBe('Induction v3 is waiting for acknowledgement')
    expect(outstandingTitle([{ kind: 'contract', title: 'Agreement' }])).toBe('Agreement is waiting for signature')
    const several = [
      { kind: 'hs', title: 'A v1' },
      { kind: 'hs', title: 'B v1' },
      { kind: 'contract', title: 'C' },
    ] as const
    expect(outstandingTitle(several)).toBe('2 H&S documents and 1 contract are waiting')
    expect(outstandingTitle(several.slice(1))).toBe('1 H&S document and 1 contract are waiting')
    expect(outstandingTitle(several.slice(0, 2))).toBe('2 H&S documents are waiting')
  })
})

describe('EmployeeOutstandingAlert', () => {
  it('AC-22.6 shows nothing when nothing is outstanding', () => {
    render(<EmployeeOutstandingAlert hsRows={[hs('Done', { status: 'Acknowledged' })]} contracts={[]} />)
    expect(screen.queryByRole('status')).toBeNull()
  })

  it('AC-47.22 links to the H&S card and moves focus to it, without repeating its buttons', () => {
    render(
      <>
        <EmployeeOutstandingAlert hsRows={[hs('Induction')]} contracts={[]} />
        <section id="hs-card" tabIndex={-1} aria-label="H&S documents" />
      </>,
    )
    expect(screen.getByRole('status').textContent).toContain('Induction v3 is waiting for acknowledgement')
    expect(screen.queryByRole('button')).toBeNull()
    fireEvent.click(screen.getByRole('link', { name: 'Go to H&S documents' }))
    expect(document.activeElement).toBe(screen.getByRole('region', { name: 'H&S documents' }))
  })

  it('AC-22.6 offers no H&S link for a waiting contract alone', () => {
    render(<EmployeeOutstandingAlert hsRows={[]} contracts={[{ title: 'Agreement', status: 'Sent' }]} />)
    expect(screen.getByRole('status').textContent).toContain('Agreement is waiting for signature')
    expect(screen.queryByRole('link', { name: 'Go to H&S documents' })).toBeNull()
  })
})
