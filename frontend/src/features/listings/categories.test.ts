import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../test/apiClient'
import { applyLanguage } from '../../i18n/store'
import { categoryName, reloadCategories } from './categories'

vi.mock('../../api/client', () => import('../../test/apiClient'))

describe('categoryName', () => {
  afterEach(() => {
    applyLanguage('ro')
  })

  it('given the Romanian language when called then returns the displayName from the server', () => {
    applyLanguage('ro')

    expect(categoryName({ key: 'Textbook', displayName: 'Manuale' })).toBe('Manuale')
  })

  it('given the English language with a known key when called then returns the translated built-in name', () => {
    applyLanguage('en')

    // The dictionary's English label for Textbook ("Textbooks") wins over the API display name.
    expect(categoryName({ key: 'Textbook', displayName: 'ignored' })).toBe('Textbooks')
  })

  it('given the English language with an unknown key when called then falls back to the displayName', () => {
    applyLanguage('en')

    // Cast to bypass the enum: the fallback runs when the i18n store has no "listings.category.<key>".
    expect(categoryName({ key: 'NotAKey' as never, displayName: 'DB Name' })).toBe('DB Name')
  })
})

describe('reloadCategories', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset()
  })

  it('given no in-flight request when called then asks the api and updates', async () => {
    vi.mocked(api.get).mockResolvedValue({ items: [{ key: 'Textbook', displayName: 'X', description: null, isActive: true }], count: 1 })

    await reloadCategories()

    expect(api.get).toHaveBeenCalledWith('/categories', { auth: false })
  })

  it('given a request already in flight when reloadCategories is called then waits for it then runs another', async () => {
    let resolveFirst: ((value: unknown) => void) | null = null
    vi.mocked(api.get).mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          resolveFirst = (v) => resolve(v)
        }),
    )
    vi.mocked(api.get).mockResolvedValueOnce({ items: [{ key: 'Notes', displayName: 'N', description: null, isActive: true }], count: 1 })

    // Starts the first (in-flight) request.
    const first = reloadCategories()
    // Start the second: it must wait for the first before kicking its own off.
    const second = reloadCategories()

    // Resolve the first now so both can finish.
    resolveFirst!({ items: [{ key: 'Textbook', displayName: 'T', description: null, isActive: true }], count: 1 })
    await first
    await second

    expect(vi.mocked(api.get).mock.calls.length).toBe(2)
  })
})
