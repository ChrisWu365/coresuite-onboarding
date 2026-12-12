import { Link } from '@tanstack/react-router'

/** Shown for a URL that matches no route. */
export function PageNotFound() {
  return (
    <div className="flex flex-col items-center gap-3 p-12 text-center">
      <h1 className="text-title text-foreground">Page not found</h1>
      <p className="text-sm text-body">The page you are looking for does not exist.</p>
      <Link to="/" className="text-sm font-medium text-accent hover:underline">
        Go home
      </Link>
    </div>
  )
}
