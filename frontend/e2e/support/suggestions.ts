// Fixed answers for the three ML suggestion endpoints, so a test does not depend on what the models say (or on
// whether they are there at all: the photo model is turned off in e2e). The service worker (public/sw.js) leaves
// these POSTs to another origin alone, so page.route sees them also on the production build.

import type { Page } from '@playwright/test'
import { API_URL, BASE_URL } from './env.ts'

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
      page.route(`${API_URL}/api/v1/listings/${path}`, (route) =>
        // The API is another origin than the page: without this header the browser rejects the answer.
        route.fulfill({ json, headers: { 'Access-Control-Allow-Origin': BASE_URL } }),
      ),
    ),
  )
}
