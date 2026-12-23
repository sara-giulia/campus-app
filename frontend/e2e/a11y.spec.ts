// WCAG 2 AA audit of the public pages through axe-core. Catches regressions the eslint-plugin-jsx-a11y rules
// cannot see at build time (contrast, missing labels on composed components, landmarks). Runs anonymously so
// it does not spend the "login" rate-limit budget documented in login.spec.ts.
import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'

test.use({ storageState: { cookies: [], origins: [] } })

const PUBLIC_PAGES: ReadonlyArray<{ name: string; path: string }> = [
  { name: 'home', path: '/' },
  { name: 'browse', path: '/listings' },
  { name: 'login', path: '/login' },
  { name: 'register', path: '/register' },
  { name: 'forgot-password', path: '/forgot-password' },
]

test.describe('Accessibility (axe-core, WCAG 2 AA)', () => {
  for (const { name, path } of PUBLIC_PAGES) {
    test(`Given_PublicPage_${name}_When_Auditing_Then_HasNoWcagAaViolations`, async ({ page }) => {
      await page.goto(path)
      await page.waitForLoadState('networkidle')

      const { violations } = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze()

      expect(violations, violations.map((v) => `${v.id}: ${v.help}`).join('\n')).toEqual([])
    })
  }
})
