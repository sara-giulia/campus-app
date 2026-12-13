// The test double of src/api/client.ts. In a test file:
//   vi.mock('<relative path>/api/client', () => import('<relative path>/test/apiClient'))
// then import { api } from the real path: it is this object, so expect(api.post).toHaveBeenCalledWith(...) works.
import { vi } from 'vitest'

export { ApiError } from '../api/errors'

export const api = {
  get: vi.fn(),
  post: vi.fn(),
  put: vi.fn(),
  delete: vi.fn(),
}
export const request = vi.fn()
export const refreshTokens = vi.fn()
export const openStream = vi.fn()

type Method = keyof typeof api

// What the API answers for each path (query string included), for one method:
//   answer('get', { '/categories': categories, '/members/me/favorites?page=1&pageSize=10': favorites })
// An Error value is thrown (an ApiError for an error answer), a Promise is waited for (pending()),
// anything else is the answer. A path missing from the table fails the test with its name.
// Calling answer again for the same method replaces the table (the server after a change).
// DOMException is checked too: in jsdom it does not inherit from Error, so `instanceof Error`
// alone would resolve an AbortError value instead of rejecting with it.
export function answer(method: Method, table: Record<string, unknown>): void {
  api[method].mockImplementation((path: string) => {
    if (!(path in table)) return Promise.reject(new Error(`No answer for ${method.toUpperCase()} ${path}`))
    const value = table[path]
    const shouldReject = value instanceof Error || value instanceof DOMException
    return shouldReject ? Promise.reject(value) : Promise.resolve(value)
  })
}

// An answer that never comes: the page stays in its loading state.
export function pending(): Promise<never> {
  return new Promise<never>(() => {})
}
