import js from '@eslint/js'
import boundaries from 'eslint-plugin-boundaries'
import reactHooks from 'eslint-plugin-react-hooks'
import tseslint from 'typescript-eslint'

// Same-module / same-feature matching uses the folder names captured by the element patterns below.
const sameModule = { module: '{{ from.element.captured.module }}' }
const ownFeature = { ...sameModule, feature: '{{ from.element.captured.feature }}' }
const ALL = ['api', 'shared', 'feature', 'components', 'routes', 'auth', 'lib', 'test']
const allow = (types, captured) => ({ allow: { to: { element: { types, ...(captured && { captured }) } } } })

// A palette colour utility: optional variants, a colour prefix, a palette name and a numeric shade.
const PALETTE_CLASS =
  '/(^|[\\s:!-])(bg|text|border|ring|fill|stroke|divide|outline|accent|placeholder|from|via|to|decoration|caret|shadow)-(slate|gray|zinc|neutral|stone|red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose)-\\d/'

// An arbitrary colour value with a colour prefix: bg-[#fff], text-[rgb(...)], border-[oklch(...)].
const ARBITRARY_COLOUR_CLASS =
  '/(^|[\\s:!-])(bg|text|border|ring|fill|stroke|divide|outline|accent|placeholder|from|via|to|decoration|caret|shadow)-\\[(#|(rgba?|hsla?|oklch|oklab|lab|lch|hwb|color)\\()/'

const PALETTE_MESSAGE = 'Use the design tokens, not a Tailwind palette colour (docs/rules/02-frontend-react.md section 3).'
const RAW_FILE_INPUT = {
  // type="file", type={'file'} and type={`file`} (a template literal without expressions).
  selector:
    "JSXOpeningElement[name.name='input']:has(JSXAttribute[name.name='type']:matches([value.value='file'], [value.expression.value='file'], [value.expression.quasis.0.value.raw='file'][value.expression.expressions.length=0]))",
  message: 'Use FileInput from @/components/ui/file-input instead of a raw <input type="file">.',
}
// Portals keep their old styling and raw inputs until slice 25.
const PORTALS = ['src/features/hr/portal/**', 'src/features/hr/hs-portal/**', 'src/features/hr/shared/portal-states.tsx']
const TOKEN_SCOPE = ['src/features/**/*.{ts,tsx}', 'src/components/layout/**/*.{ts,tsx}', 'src/routes/**/*.{ts,tsx}']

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
    // Design tokens only (AC-21.1, docs/rules/02-frontend-react.md section 3): no Tailwind palette colour
    // utilities (e.g. `bg-red-500`, `hover:text-slate-700`); token utilities have no numeric shade, so they pass.
    // Also guards raw file inputs here, because a later `no-restricted-syntax` object would replace this one
    // for the files both cover (flat config does not merge rule options).
    files: TOKEN_SCOPE,
    ignores: PORTALS,
    rules: {
      'no-restricted-syntax': [
        'error',
        { selector: `Literal[value=${PALETTE_CLASS}]`, message: PALETTE_MESSAGE },
        { selector: `TemplateElement[value.raw=${PALETTE_CLASS}]`, message: PALETTE_MESSAGE },
        { selector: `Literal[value=${ARBITRARY_COLOUR_CLASS}]`, message: PALETTE_MESSAGE },
        { selector: `TemplateElement[value.raw=${ARBITRARY_COLOUR_CLASS}]`, message: PALETTE_MESSAGE },
        RAW_FILE_INPUT,
      ],
    },
  },
  {
    // Every file upload goes through the shared FileInput (AC-21.13). Files in TOKEN_SCOPE are covered above.
    files: ['src/**/*.tsx'],
    ignores: ['src/components/ui/**', ...PORTALS, ...TOKEN_SCOPE],
    rules: { 'no-restricted-syntax': ['error', RAW_FILE_INPUT] },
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
