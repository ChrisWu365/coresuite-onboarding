import type { ComponentProps, ReactNode } from 'react'
import { Input } from '@/components/ui/input'
import { NativeSelect } from '@/components/ui/native-select'

/** The longest search the API accepts. */
const MAX_SEARCH = 254

type Props<Sort extends string> = Readonly<{
  searchLabel: string
  inputProps: ComponentProps<typeof Input>
  /** undefined = the default order. */
  sort: Sort | undefined
  /** The default first, with the value ''. */
  sortOptions: readonly (readonly [Sort | '', string])[]
  onSortChange: (sort: Sort | undefined) => void
  /** Further filters, between the search and the order. */
  children?: ReactNode
}>

export function ListToolbar<Sort extends string>({ searchLabel, inputProps, sort, sortOptions, onSortChange, children }: Props<Sort>) {
  return (
    <div className="my-2 ml-auto flex flex-wrap items-center gap-2">
      <Input
        type="search"
        aria-label={searchLabel}
        placeholder="Search name, position or full email"
        maxLength={MAX_SEARCH}
        className="w-72 max-w-full"
        {...inputProps}
      />
      {children}
      <NativeSelect
        aria-label="Order"
        className="h-9 w-auto"
        value={sort ?? ''}
        onChange={(event) => onSortChange(sortOptions.find(([value]) => value === event.target.value)?.[0] || undefined)}
      >
        {sortOptions.map(([value, label]) => (
          <option key={value} value={value}>
            {label}
          </option>
        ))}
      </NativeSelect>
    </div>
  )
}
