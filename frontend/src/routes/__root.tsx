import { Outlet, createRootRoute } from '@tanstack/react-router'

// No guard and no layout here: each area has its own in its layout route, and the sign-in callback needs neither.
export const Route = createRootRoute({ component: Outlet })
