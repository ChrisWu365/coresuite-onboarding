import { createContext } from 'react'
import type { UnsavedStore } from './unsaved-store'

/** Without a provider (a component rendered on its own) nothing is guarded. */
export const UnsavedContext = createContext<UnsavedStore | undefined>(undefined)
