import { createFileRoute, redirect } from '@tanstack/react-router'

// Candidate links already sent by email start with /apply/. AC-45.20: this redirect has no end date.
export const Route = createFileRoute('/apply/$token')({
  beforeLoad: ({ location }) => {
    throw redirect({ href: location.href.replace(/^\/apply\//i, '/onboard/'), replace: true })
  },
})
