import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'

type Added = Readonly<{ list: string; ids: readonly string[] }>

/** A list is what is searched and filtered, in its order; not the page of it. */
const listOf = (query: object) => JSON.stringify({ ...query, page: undefined })

/** "Select all N in this list" (AC-53.5, AC-62.4): asks who matches the list shown and adds them. */
export function useSelectAll<Query extends object>(
  query: Query,
  selected: ReadonlySet<string>,
  onAdd: (ids: readonly string[]) => void,
  listIds: (query: Query) => Promise<{ ids: string[] }>,
) {
  const list = listOf(query)
  const request = useMutation({ mutationFn: listIds })
  // Who was added from which list; offered again once somebody of them is unticked.
  const [added, setAdded] = useState<Added>()
  return {
    pending: request.isPending,
    // Of the list shown only: Retry acts on it.
    failed: request.isError && listOf(request.variables) === list,
    done: added?.list === list && added.ids.every((id) => selected.has(id)),
    select: () =>
      request.mutate(query, {
        onSuccess: ({ ids }) => {
          onAdd(ids)
          setAdded({ list, ids })
        },
      }),
    /** Drops a request that is still on the way: Clear must not be undone by it. */
    reset: () => {
      request.reset()
      setAdded(undefined)
    },
  }
}

export type SelectAll = ReturnType<typeof useSelectAll>
