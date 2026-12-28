import { usePageTitle } from './use-page-title'
import { Link } from '@tanstack/react-router'

/** Shown for a URL that matches no route; `home` is the start of the area it was asked in. */
// `data` is the router's own prop, accepted and ignored: this is also its default not-found component (its full props type
// refers back to the route tree and would be circular).
export function PageNotFound({ home = '/app' }: Readonly<{ data?: unknown; home?: '/app' | '/platform' }>) {
  usePageTitle('Page not found')
  return (
    <div className="flex flex-col items-center gap-3 p-12 text-center">
      <h1 className="text-title text-foreground">Page not found</h1>
      <p className="text-sm text-body">The page you are looking for does not exist.</p>
      <Link to={home} className="text-sm font-medium text-accent hover:underline">
        Go home
      </Link>
    </div>
  )
}
