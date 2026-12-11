// Fixed answers for the three ML suggestion endpoints, so a test does not depend on what the models say (or on
// whether they are there at all: the photo model is turned off in e2e). The service worker (public/sw.js) leaves
// these POSTs alone, so page.route sees them also on the production build.

import type { Page } from '@playwright/test'
import { BASE_URL } from './env.ts'

export const SUGGESTED = {
  price: 123,
  textCategory: 'Electronics',
  photoCategory: 'Notes',
} as const

export async function mockSuggestions(page: Page): Promise<void> {
  const answers = {
    'price-suggestion': { suggestedPrice: SUGGESTED.price },
    'category-suggestion': { category: SUGGESTED.textCategory, confidence: 0.9 },
    'category-suggestion/photo': { category: SUGGESTED.photoCategory, confidence: 0.8 },
  }
  await Promise.all(
    Object.entries(answers).map(([path, json]) =>
      page.route(`${BASE_URL}/api/v1/listings/${path}`, (route) =>
        route.fulfill({ json }),
      ),
    ),
  )
}
