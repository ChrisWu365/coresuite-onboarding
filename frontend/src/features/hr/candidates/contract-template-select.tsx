import { useQuery } from '@tanstack/react-query'
import type { UseFormRegisterReturn } from 'react-hook-form'
import { listContractTemplates } from '@/api/contract-templates-list-api'
import { contractTemplatesQueryKey } from '@/api/query-keys'
import { Button } from '@/components/ui/button'
import { NativeSelect } from '@/components/ui/native-select'
import { Field } from '@/features/hr/shared/text-field'

type Props = Readonly<{ id: string; registration: UseFormRegisterReturn }>

/** AC-48.7: an invitation is refused without an active template, so the form says it first. Same query as the picker. */
export function NoContractTemplate() {
  const templates = useQuery({ queryKey: contractTemplatesQueryKey, queryFn: listContractTemplates })
  if (!templates.data || templates.data.some((template) => template.isActive)) return null
  return (
    <p role="alert" className="text-sm text-danger">
      There is no active contract template. Upload one under Contract templates before inviting a candidate.
    </p>
  )
}

/** AC-13.1: the active contract templates, newest change first; the empty choice means "the most recently changed". */
export function ContractTemplateSelect({ id, registration }: Props) {
  const templates = useQuery({ queryKey: contractTemplatesQueryKey, queryFn: listContractTemplates })
  const active = templates.data?.filter((template) => template.isActive) ?? []

  if (templates.isPending) {
    return (
      <p role="status" className="text-sm text-muted-foreground">
        Loading the contract templates…
      </p>
    )
  }
  if (templates.isError) {
    return (
      <div role="alert" className="flex items-center justify-between gap-2 text-sm text-danger">
        <span>Could not load the contract templates.</span>
        <Button type="button" variant="secondary" size="sm" onClick={() => void templates.refetch()}>
          Retry
        </Button>
      </div>
    )
  }
  // The missing template is said at the top of the sheet (`NoContractTemplate`).
  if (active.length === 0) return null
  return (
    <Field id={id} label="Contract template">
      <NativeSelect id={id} {...registration}>
        <option value="">{`Most recently changed (${active[0]!.title})`}</option>
        {active.map((template) => (
          <option key={template.id} value={template.id}>
            {`${template.title} (version ${Number(template.latestVersion)})`}
          </option>
        ))}
      </NativeSelect>
    </Field>
  )
}
