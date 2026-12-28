import { createFileRoute } from '@tanstack/react-router'
import { PageNotFound } from '@/components/layout/page-not-found'

// Without this an unknown URL under /platform would fall to the root's catch-all and lose the console shell.
export const Route = createFileRoute('/platform/$')({
  component: () => <PageNotFound home="/platform" />,
})
