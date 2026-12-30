import type { ReactNode } from 'react'

/** Where the shell shows the search button: under the company switcher (full or icon rail) and in the phone bar. */
export type SearchSlotView = 'full' | 'rail' | 'bar'

/** The company shell's optional slot for it. The layout never imports a feature: the route passes it in. */
export type SearchSlot = (view: SearchSlotView) => ReactNode
