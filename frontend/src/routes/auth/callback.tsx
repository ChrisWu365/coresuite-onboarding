import { usePageTitle } from '@/components/layout/use-page-title'
import { createFileRoute, redirect } from '@tanstack/react-router'
import { TriangleAlert } from 'lucide-react'
import { Card, CardContent } from '@/components/ui/card'
import { safeReturnAddress } from '@/auth/return-address'
import { userManager } from '@/auth/userManager'

export const Route = createFileRoute('/auth/callback')({
  // Done in beforeLoad rather than in an effect: the authorization code is single-use,
  // and StrictMode runs effects twice in development.
  beforeLoad: async () => {
    const user = await userManager.signinCallback()
    throw redirect({ href: safeReturnAddress(user?.state), replace: true })
  },
  errorComponent: CallbackError,
})

// Reached when the code exchange fails, e.g. the callback URL was reloaded or bookmarked.
function CallbackError() {
  usePageTitle('Sign-in')
  return (
    <div className="flex min-h-screen items-center justify-center bg-background p-6 text-foreground">
      <Card className="w-full max-w-sm">
        <CardContent className="flex flex-col items-center gap-3 p-8 text-center">
          <TriangleAlert aria-hidden="true" className="size-5 text-danger" />
          <p className="font-semibold text-foreground">Sign-in could not be completed</p>
          <p className="text-sm text-body">The sign-in link is no longer valid. Please start again.</p>
          {/* A plain link on purpose: a full page load re-runs the auth guard from a clean state. */}
          <a href="/app" className="text-sm font-medium text-accent hover:underline">
            Sign in again
          </a>
        </CardContent>
      </Card>
    </div>
  )
}
