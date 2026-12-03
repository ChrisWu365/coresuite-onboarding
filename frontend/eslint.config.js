import js from '@eslint/js'
import boundaries from 'eslint-plugin-boundaries'
import reactHooks from 'eslint-plugin-react-hooks'
import tseslint from 'typescript-eslint'

// Same-module / same-feature matching uses the folder names captured by the element patterns below.
const sameModule = { module: '{{ from.element.captured.module }}' }
const ownFeature = { ...sameModule, feature: '{{ from.element.captured.feature }}' }
const ALL = ['api', 'shared', 'feature', 'components', 'routes', 'auth', 'lib', 'test']
const allow = (types, captured) => ({ allow: { to: { element: { types, ...(captured && { captured }) } } } })

export default tseslint.config(
  {
    ignores: [
      'dist',
      'coverage',
      'node_modules',
      'playwright-report',
      'test-results',
      'src/api/schema.d.ts',
      'src/routeTree.gen.ts',
    ],
  },
  js.configs.recommended,
  tseslint.configs.recommendedTypeChecked,
  reactHooks.configs.flat.recommended,
  {
    languageOptions: {
      parserOptions: {
        project: ['./tsconfig.app.json', './tsconfig.node.json'],
        tsconfigRootDir: import.meta.dirname,
      },
    },
  },
  {
    // TanStack Router signals navigation by throwing `redirect(...)`, a Response-based type that is not an Error.
    rules: {
      '@typescript-eslint/only-throw-error': [
        'error',
        { allow: [{ from: 'package', package: '@tanstack/router-core', name: 'Redirect' }] },
      ],
    },
  },
  {
    // The config file itself is plain JS outside every tsconfig.
    files: ['**/*.js'],
    extends: [tseslint.configs.disableTypeChecked],
  },
  {
    // API layer: only *-api.ts modules and src/api talk to the generated client.
    files: ['src/**/*.{ts,tsx}'],
    ignores: ['src/api/**', 'src/**/*-api.ts'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          patterns: [
            {
              group: ['@/api/client', '**/api/client'],
              message: 'Import the API client only from *-api.ts modules or src/api; call an API module instead.',
            },
          ],
        },
      ],
    },
  },
  {
    // Import boundaries (docs/rules/02-frontend-react.md section 4).
    files: ['src/**/*.{ts,tsx}'],
    plugins: { boundaries },
    settings: {
      'import/resolver': { typescript: { project: './tsconfig.app.json' } },
      // Order matters: `shared` must win over the generic `feature` pattern.
      'boundaries/elements': [
        { type: 'api', pattern: 'src/api' },
        { type: 'shared', pattern: 'src/features/*/shared', capture: ['module'] },
        { type: 'feature', pattern: 'src/features/*/*', capture: ['module', 'feature'] },
        { type: 'components', pattern: 'src/components' },
        { type: 'routes', pattern: 'src/routes' },
        { type: 'auth', pattern: 'src/auth' },
        { type: 'lib', pattern: 'src/lib' },
        { type: 'test', pattern: 'src/test' },
      ],
      // The entry point wires everything together.
      'boundaries/files': [
        { pattern: 'src/main.tsx', category: 'entry' },
        { pattern: ['**/*.test.{ts,tsx}', 'src/**/__mocks__/**'], category: 'test' },
        { pattern: 'src/index.css', category: 'entry-asset' },
        { pattern: 'src/routeTree.gen.ts', category: 'entry-asset' },
      ],
    },
    rules: {
      'boundaries/dependencies': [
        'error',
        {
          default: 'disallow',
          policies: [
            // A feature sees the foundations, its own module's shared code and only its own folder.
            { from: { element: { type: 'feature' } }, ...allow(['api', 'components', 'lib', 'auth']) },
            { from: { element: { type: 'feature' } }, ...allow(['shared'], sameModule) },
            { from: { element: { type: 'feature' } }, ...allow(['feature'], ownFeature) },
            { from: { element: { type: 'shared' } }, ...allow(['api', 'components', 'lib', 'auth']) },
            { from: { element: { type: 'shared' } }, ...allow(['shared'], sameModule) },
            { from: { element: { type: 'routes' } }, ...allow(['feature', 'shared', 'api', 'components', 'lib', 'auth', 'routes']) },
            { from: { element: { type: 'components' } }, ...allow(['components', 'api', 'lib', 'auth']) },
            { from: { element: { type: 'auth' } }, ...allow(['auth', 'api', 'lib']) },
            { from: { element: { type: 'api' } }, ...allow(['api', 'auth', 'lib']) },
            { from: { element: { type: 'lib' } }, ...allow(['lib']) },
            // Tests and test helpers may reach anything (they wire several features together).
            { from: { file: { categories: 'test' } }, allow: { to: { element: { types: ALL } } } },
            { from: { file: { categories: 'test' } }, allow: { to: { file: { categories: 'entry-asset' } } } },
            { from: { element: { type: 'test' } }, allow: { to: { element: { types: ALL } } } },
            { from: { element: { type: 'test' } }, allow: { to: { file: { categories: 'entry-asset' } } } },
            { from: { file: { categories: 'entry' } }, allow: { to: { file: { categories: 'entry-asset' } } } },
            { from: { file: { categories: 'entry' } }, allow: { to: { element: { types: ['routes', 'auth', 'api', 'components', 'lib'] } } } },
          ],
        },
      ],
      // Unclassified files or imports must not slip past the rule above.
      'boundaries/no-unknown-files': 'error',
      'boundaries/no-unknown-dependencies': 'error',
    },
  },
)
