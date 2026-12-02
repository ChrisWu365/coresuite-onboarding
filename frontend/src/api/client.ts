import createClient from 'openapi-fetch'
import type { paths } from './schema'

// Same origin in every environment: Caddy (prod) and the Vite proxy (dev) forward backend paths.
export const api = createClient<paths>({ baseUrl: '/' })
