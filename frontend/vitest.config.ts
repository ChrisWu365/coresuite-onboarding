import { fileURLToPath, URL } from 'node:url'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

// Kept apart from vite.config.ts on purpose: the router plugin's code splitting and the dev proxy
// have no place in unit tests, and the production build stays free of test settings.
export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  test: {
    environment: 'jsdom',
    // Only colocated unit tests; Playwright owns e2e/.
    include: ['src/**/*.test.{ts,tsx}'],
    setupFiles: ['src/test/setup.ts'],
    mockReset: true,
    coverage: {
      provider: 'v8',
      reporter: ['text-summary', 'text', 'lcov'],
      reportsDirectory: 'coverage',
      include: ['src/**'],
      exclude: [
        'src/api/schema.d.ts',
        'src/routeTree.gen.ts',
        'src/main.tsx', // bootstrap only
        'src/**/*.test.{ts,tsx}',
        'src/test/**',
        'src/**/__mocks__/**',
      ],
    },
  },
})
