import { createFileRoute, redirect } from '@tanstack/react-router'
import { TriangleAlert } from 'lucide-react'
import { userManager } from '@/auth/userManager'

export const Route = createFileRoute('/auth/callback')({
  // Done in beforeLoad rather than in an effect: the authorization code is single-use,
  // and StrictMode runs effects twice in development.
  beforeLoad: async () => {
    await userManager.signinCallback()
    throw redirect({ to: '/sites', replace: true })
  },
  errorComponent: CallbackError,
})

// Reached when the code exchange fails, e.g. the callback URL was reloaded or bookmarked.
function CallbackError() {
  return (
    <div className="flex min-h-screen items-center justify-center bg-slate-50/50 p-6 text-slate-900">
      <section className="flex max-w-sm flex-col items-center gap-3 rounded-lg border border-slate-200/80 bg-white p-8 text-center shadow-xs">
        <TriangleAlert className="size-5 text-rose-700" />
        <p className="text-sm font-medium">Sign-in could not be completed</p>
        <p className="text-sm text-slate-600">The sign-in link is no longer valid. Please start again.</p>
        {/* A plain link on purpose: a full page load re-runs the auth guard from a clean state. */}
        <a href="/" className="text-sm font-medium text-indigo-600 hover:underline">
          Sign in again
        </a>
      </section>
    </div>
  )
}
