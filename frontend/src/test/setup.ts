// Loaded by Vitest before every unit test file (vitest.config.ts, setupFiles).
// Adds the jest-dom matchers (toBeInTheDocument, toHaveValue...) to expect, and unmounts
// what Testing Library rendered after each test (globals are off, so it is not automatic).
import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach } from 'vitest'

afterEach(() => {
  cleanup()
})
