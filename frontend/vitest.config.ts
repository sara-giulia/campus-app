import { defineConfig, mergeConfig } from 'vitest/config'
import viteConfig from './vite.config.ts'

// Unit tests (Vitest + Testing Library in jsdom). Run with `npm test` or `npm run test:coverage`.
// Only src/ is collected: the Playwright specs in e2e/ run with `npm run e2e`, and the
// node:test files in tests/ run with `npm run test:node`.
export default mergeConfig(
  viteConfig,
  defineConfig({
    test: {
      environment: 'jsdom',
      setupFiles: ['./src/test/setup.ts'],
      // On Windows + jsdom some tests (cold module imports, long user-event type sequences) regularly
      // run past the 5s default; give every test more headroom so coverage runs are deterministic.
      testTimeout: 30000,
      include: ['src/**/*.{test,spec}.{ts,tsx}'],
      exclude: ['node_modules/**', 'dist/**', 'e2e/**', 'tests/**'],
      coverage: {
        provider: 'v8',
        include: ['src/**/*.{ts,tsx}'],
        exclude: ['src/**/*.{test,spec}.{ts,tsx}', 'src/test/**', 'src/main.tsx', 'src/**/*.d.ts'],
        reporter: ['text', 'html', 'lcov'],
        reportsDirectory: './coverage',
        // MIN-06: blocking coverage gate. `npm run test:coverage` exits non-zero and the
        // Frontend CI job fails when any of these drop below the threshold.
        thresholds: {
          lines: 80,
          functions: 80,
          branches: 75,
          statements: 80,
        },
      },
    },
  }),
)
