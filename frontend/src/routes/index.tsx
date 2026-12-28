import { createFileRoute, redirect } from '@tanstack/react-router'

// AC-45.18: the query travels along, because `/?company=<id>` is where the invitation page leads.
export const Route = createFileRoute('/')({
  beforeLoad: ({ location }) => {
    throw redirect({ href: `/app${location.href.slice(1)}`, replace: true })
  },
})
