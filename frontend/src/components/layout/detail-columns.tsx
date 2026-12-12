import type { ReactNode } from 'react'

type Props = Readonly<{
  /** The operational records: about two thirds of the width. */
  main: ReactNode
  /** The reference panels: they follow the main column when the screen is narrow. */
  side: ReactNode
}>

/** The two columns of a detail page. Wrapping (not a breakpoint) stacks the side column under the main one. */
export function DetailColumns({ main, side }: Props) {
  return (
    <div className="flex flex-wrap items-start gap-5">
      <div className="flex min-w-0 flex-[2_1_560px] flex-col gap-5">{main}</div>
      <div className="flex min-w-0 flex-[1_1_300px] flex-col gap-5">{side}</div>
    </div>
  )
}
