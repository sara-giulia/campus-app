// Loaded by Vitest before every unit test file (vitest.config.ts, setupFiles).
// Adds the jest-dom matchers (toBeInTheDocument, toHaveValue...) to expect, starts every test in
// Romanian, and after each test unmounts what Testing Library rendered (globals are off, so it is not
// automatic), puts the real timers back, resets every mock and stub and empties localStorage.
import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach, beforeEach, vi } from 'vitest'
import { applyLanguage } from '../i18n/store'

// Node 25+ has its own localStorage global, undefined without --localstorage-file, and it hides the one
// of jsdom: put jsdom's back (Vitest keeps the JSDOM instance in globalThis.jsdom). No effect on Node 20-24.
const jsdomWindow = (globalThis as { jsdom?: { window: Window } }).jsdom?.window
if (jsdomWindow && globalThis.localStorage === undefined) {
  Object.defineProperty(globalThis, 'localStorage', { value: jsdomWindow.localStorage, configurable: true })
  Object.defineProperty(globalThis, 'sessionStorage', { value: jsdomWindow.sessionStorage, configurable: true })
}

beforeEach(() => {
  applyLanguage('ro')
})

afterEach(() => {
  cleanup()
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.resetAllMocks()
  vi.unstubAllGlobals()
  localStorage.clear()
})
