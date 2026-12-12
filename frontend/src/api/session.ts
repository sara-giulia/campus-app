// The two things that every call using the refresh cookie needs.

// The API reads the cookie only together with this header, which a form on another site cannot send (CSRF).
export const AUTH_HEADERS: Record<string, string> = { 'X-CampusMarket-Auth': '1' }

// One call with the cookie at a time, across all tabs: the API replaces the refresh token on every refresh
// and treats a second use of the old one as theft (it ends every session of the member).
// Web Locks exist on https and localhost; without them only the single flight inside one tab applies.
export function withSessionLock<T>(task: () => Promise<T>): Promise<T> {
  const locks = globalThis.navigator?.locks
  return locks ? (locks.request('campusmarket.session', task) as Promise<T>) : task()
}
