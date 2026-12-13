// Real ESLint (CI-bonus-a) on top of oxlint.
// Oxlint stays as the fast first pass (npm run lint:oxlint). ESLint adds the two rule sets oxlint
// does not cover: eslint-plugin-react-hooks (the rules of hooks + exhaustive-deps) and
// eslint-plugin-jsx-a11y (accessibility on JSX).
//
// Parser: @babel/eslint-parser with the TypeScript and JSX syntax plugins — the project is on
// TypeScript 7.0, which @typescript-eslint does not support yet, but these two rule sets only need
// AST matching (no type information), so Babel's parser is enough.
import js from '@eslint/js'
import babelParser from '@babel/eslint-parser'
import reactHooks from 'eslint-plugin-react-hooks'
import jsxA11y from 'eslint-plugin-jsx-a11y'
import globals from 'globals'

const sharedGlobals = {
  ...globals.browser,
  ...globals.node,
  ...globals.es2024,
  ...globals.serviceworker,
}

const sharedPlugins = {
  'react-hooks': reactHooks,
  'jsx-a11y': jsxA11y,
}

// Rules tuned for this codebase.
//   - react-hooks: rules-of-hooks stays an error; exhaustive-deps a warning.
//     The newer "refs" / "set-state-in-effect" lints in the recommended preset v6 flag patterns the
//     app uses intentionally, so they are downgraded to "off" (the code is intentional and tested).
//   - jsx-a11y: the recommended preset is on, but with ignoreNonDOM for the role / autoFocus checks
//     so <RequireAuth role="Admin"> and other custom components with a "role" prop are not flagged
//     as DOM ARIA roles. autoFocus (focus first input when a form opens) and click-outside-to-close
//     overlays are long-standing UX in the app; both rules are off.
const sharedRules = {
  ...reactHooks.configs.recommended.rules,
  ...jsxA11y.flatConfigs.recommended.rules,

  'no-undef': 'off',
  'no-unused-vars': 'off',
  'no-empty': ['error', { allowEmptyCatch: true }],
  'no-empty-pattern': ['error', { allowObjectPatternsAsParameters: true }],

  'react-hooks/rules-of-hooks': 'error',
  'react-hooks/exhaustive-deps': 'warn',
  'react-hooks/refs': 'off',
  'react-hooks/set-state-in-effect': 'off',

  'jsx-a11y/aria-role': ['error', { ignoreNonDOM: true }],
  'jsx-a11y/no-autofocus': 'off',
  'jsx-a11y/click-events-have-key-events': 'off',
  'jsx-a11y/no-noninteractive-element-interactions': 'off',
}

const parserOpts = (isTSX) => ({
  requireConfigFile: false,
  ecmaVersion: 2024,
  sourceType: 'module',
  babelOptions: {
    babelrc: false,
    configFile: false,
    parserOpts: {
      plugins: [
        // disallowAmbiguousJSXLike only matters for .tsx (where "<T>() => ..." could be JSX); in a
        // plain .ts file the syntax is unambiguous, so leave it off there.
        ['typescript', { isTSX, disallowAmbiguousJSXLike: false }],
        ...(isTSX ? ['jsx'] : []),
        'importAttributes',
        'topLevelAwait',
      ],
    },
  },
})

export default [
  {
    // What ESLint looks at. Build output, dependencies, coverage and Playwright artifacts stay out.
    ignores: ['dist/**', 'coverage/**', 'node_modules/**', 'test-results/**', 'playwright-report/**', 'blob-report/**', 'playwright/.auth/**', 'public/**'],
  },
  js.configs.recommended,
  {
    // An existing "eslint-disable-next-line" comment in the source (e.g. ListingPriceField.tsx) is
    // kept as documentation even when the rule it silences no longer fires; do not warn on it.
    linterOptions: { reportUnusedDisableDirectives: 'off' },
  },
  {
    files: ['**/*.{ts,js,mjs,cjs}'],
    languageOptions: {
      parser: babelParser,
      parserOptions: parserOpts(false),
      globals: sharedGlobals,
    },
    plugins: sharedPlugins,
    rules: sharedRules,
  },
  {
    files: ['**/*.{tsx,jsx}'],
    languageOptions: {
      parser: babelParser,
      parserOptions: parserOpts(true),
      globals: sharedGlobals,
    },
    plugins: sharedPlugins,
    rules: sharedRules,
  },
  {
    // Playwright fixtures: the "async ({}, use) => ..." empty-object destructuring is the documented
    // way to declare a fixture that uses no other fixture, so no-empty-pattern does not apply.
    files: ['e2e/**/*.{ts,tsx}'],
    rules: { 'no-empty-pattern': 'off' },
  },
]
