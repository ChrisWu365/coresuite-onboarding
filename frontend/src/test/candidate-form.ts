import { fireEvent } from '@testing-library/react'
import type { openNewCandidate } from '@/test/candidates'

type Sheet = Awaited<ReturnType<typeof openNewCandidate>>

export function fill(sheet: Sheet, values: { name?: string; email?: string; position?: string; pay?: string; mobile?: string; start?: string } = {}) {
  fireEvent.change(sheet.getByLabelText('Preferred name'), { target: { value: values.name ?? ' Grace Hopper ' } })
  fireEvent.change(sheet.getByLabelText('Email'), { target: { value: values.email ?? ' grace@example.com ' } })
  fireEvent.change(sheet.getByLabelText('Job role'), { target: { value: values.position ?? 'Admiral' } })
  fireEvent.change(sheet.getByLabelText('Pay rate (NZD per hour)'), { target: { value: values.pay ?? '31.25' } })
  fireEvent.change(sheet.getByLabelText('Start date'), { target: { value: values.start ?? '2026-12-14' } })
  fireEvent.change(sheet.getByLabelText('Mobile phone (optional)'), { target: { value: values.mobile ?? '' } })
}

export const submit = (sheet: Sheet) => fireEvent.click(sheet.getByRole('button', { name: 'Create candidate' }))
