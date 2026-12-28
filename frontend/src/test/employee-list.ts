import { fireEvent, screen, within } from '@testing-library/react'
import type { Employee } from '@/api/employees-list-api'
import { noor } from './employees'

/** `Person 001` … in the order the server sends them. */
export const people = (count: number): Employee[] =>
  Array.from({ length: count }, (_, i) => {
    const n = String(i + 1).padStart(3, '0')
    return { ...noor, id: `00000000-0000-4000-8000-000000000${n}`, fullName: `Person ${n}`, email: `p${n}@example.com` }
  })

/** The names of the listed rows, in order. */
export const names = () => screen.getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('link')[0]!.textContent)
export const box = () => screen.getByRole<HTMLInputElement>('searchbox', { name: 'Search employees' })
export const button = (name: string) => screen.getByRole<HTMLButtonElement>('button', { name })
export const type = (value: string) => fireEvent.change(box(), { target: { value } })
