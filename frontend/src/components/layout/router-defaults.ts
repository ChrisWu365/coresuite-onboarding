import { PageNotFound } from '@/components/layout/page-not-found'
import { RouteError } from '@/components/layout/route-error'

/** Router options shared by the app (main.tsx) and the test renderer, so they cannot drift apart. */
export const routerDefaults = { defaultErrorComponent: RouteError, defaultNotFoundComponent: PageNotFound }
