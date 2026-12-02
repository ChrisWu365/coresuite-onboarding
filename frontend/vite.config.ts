import { fileURLToPath, URL } from 'node:url'
import tailwindcss from '@tailwindcss/vite'
import { tanstackRouter } from '@tanstack/router-plugin/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Paths owned by the backend. Must stay in sync with the Caddyfile so dev and prod share one origin.
const backendPaths = ['/api', '/connect', '/account', '/.well-known']
const backendUrl = 'http://localhost:5080'

export default defineConfig({
  plugins: [
    // Must run before the React plugin so generated route code is transformed.
    // Colocated unit tests (*.test.tsx) live next to the routes and must not become routes.
    tanstackRouter({ target: 'react', autoCodeSplitting: true, routeFileIgnorePattern: '\\.test\\.' }),
    react(),
    tailwindcss(),
  ],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  server: {
    port: 5173,
    strictPort: true,
    // changeOrigin must stay false (Vite's string shorthand turns it on): the OpenIddict issuer
    // follows the Host header, so the API has to see the browser's host, http://localhost:5173.
    proxy: Object.fromEntries(
      backendPaths.map((path) => [path, { target: backendUrl, changeOrigin: false }]),
    ),
  },
})
