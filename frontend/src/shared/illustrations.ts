// Category illustrations live in public/illustrations/categories/<slug>.svg (see frontend/README.md).
// The slug is the category key in lower case. A key without a file (a category added later) gets fallback.svg.
const KNOWN = new Set(['textbook', 'notes', 'electronics', 'labequipment', 'other'])

export function categoryIllustration(key: string): string {
  const slug = key.toLowerCase()
  return `/illustrations/categories/${KNOWN.has(slug) ? slug : 'fallback'}.svg`
}

// The small picture for "nothing here yet" (EmptyState in app/ui, `illustration` prop).
export const EMPTY_ILLUSTRATION = '/illustrations/empty.svg'
