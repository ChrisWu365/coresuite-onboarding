import { createFileRoute } from '@tanstack/react-router'
import { PageNotFound } from '@/components/layout/page-not-found'

// Without this an unknown URL under /app would fall to the root's catch-all and lose the shell.
export const Route = createFileRoute('/app/$')({
  staticData: { access: 'every-member' },
  component: PageNotFound,
})
