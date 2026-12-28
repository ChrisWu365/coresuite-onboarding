import { usePageTitle } from './use-page-title'
import { Link, useRouter, type ErrorComponentProps } from '@tanstack/react-router'
import { Button } from '@/components/ui/button'

/** Shown instead of a blank screen when a route fails to load or render. */
export function RouteError({ reset }: ErrorComponentProps) {
  usePageTitle('Something went wrong')
  const router = useRouter()
  return (
    <div className="flex flex-col items-center gap-3 p-12 text-center">
      <p role="alert" className="text-sm text-danger">
        Something went wrong while showing this page.
      </p>
      <div className="flex items-center gap-3">
        <Button
          variant="secondary"
          size="sm"
          onClick={() => {
            reset()
            void router.invalidate()
          }}
        >
          Retry
        </Button>
        <Link to="/app" className="text-sm font-medium text-accent hover:underline">
          Go home
        </Link>
      </div>
    </div>
  )
}
