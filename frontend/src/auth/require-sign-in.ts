import { getAccessToken, signIn } from './userManager'

/**
 * The guard of the signed-in areas. The address comes from the router, because during a navigation inside the app the
 * browser's own address does not show the requested page yet.
 */
export async function requireSignIn({ location }: { location: { href: string } }) {
  if (!(await getAccessToken())) await signIn(location.href)
}
