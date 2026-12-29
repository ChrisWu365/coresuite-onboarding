import type { ReactNode } from 'react'
import type { UseFormRegisterReturn } from 'react-hook-form'
import { z } from 'zod'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { validIsoDate } from './iso-date'

/** The rules of the two fields every site assignment has, for one person or many. */
export const assignmentShape = {
  roleAtSite: z.string().trim().max(100, 'Role at site must be 100 characters or fewer.'),
  startDate: z.string().min(1, 'Start date is required.').refine(...validIsoDate()),
}

type FieldProps = Readonly<{ label: string; id: string; error: string | undefined; children: ReactNode }>

export function LabelledField({ label, id, error, children }: FieldProps) {
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      {children}
      {error && (
        <p id={`${id}-error`} role="alert" className="text-xs font-medium text-danger">
          {error}
        </p>
      )}
    </div>
  )
}

type Props = Readonly<{
  idPrefix: string
  role: UseFormRegisterReturn
  start: UseFormRegisterReturn
  roleError: string | undefined
  startError: string | undefined
}>

export function RoleAndStartFields({ idPrefix, role, start, roleError, startError }: Props) {
  return (
    <>
      <LabelledField label="Role at site (optional)" id={`${idPrefix}-role`} error={roleError}>
        <Input id={`${idPrefix}-role`} maxLength={100} aria-invalid={!!roleError} {...role} />
      </LabelledField>
      <LabelledField label="Start date" id={`${idPrefix}-start`} error={startError}>
        <Input id={`${idPrefix}-start`} type="date" aria-invalid={!!startError} {...start} />
      </LabelledField>
    </>
  )
}
