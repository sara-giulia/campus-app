import { useCallback, useEffect, useState } from 'react'
import { api } from '../api/client'
import { errorMessage, isAbort } from './errorMessage'

// Loading state for a paginated list endpoint: the last page the API returned, any load error for
// the current query, reload() that fetches again without changing the dependencies, and setError()
// so a page can surface a mutation error (remove, update) through the same banner the fetch uses.
// The fetch is aborted when the component unmounts or when the dependencies change (so a slow
// answer can never overwrite a newer one). Call sites pass the full path that already carries
// the query string.
export type ListQueryState<T> = {
  data: T | null
  error: string | null
  reload: () => void
  setError: (message: string | null) => void
}

/**
 * Fetches a paginated list from the API and keeps it in state. The hook is tiny on purpose: pages
 * that need a URL built from filters (Browse, Favorites, MemberSearch, ReportedListings) assemble
 * the path and pass it in; the hook only handles the fetch lifecycle. See MyFavoritesPage for the
 * manual pattern it replaces.
 *
 * @param path the API path with its query string (e.g. `/members?q=ana&page=2`).
 * @param deps the values the fetch depends on, like any useEffect dependency list. The hook refetches
 *             when any changes. A `version` counter lets a caller force a refetch after a mutation.
 */
export function useListQuery<T>(path: string, deps: readonly unknown[]): ListQueryState<T> {
  const [data, setData] = useState<T | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [version, setVersion] = useState(0)

  const reload = useCallback(() => setVersion((v) => v + 1), [])

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<T>(path, { signal: controller.signal })
      .then((result) => {
        setData(result)
        setError(null)
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setError(errorMessage(err))
      })
    return () => controller.abort()
    // The caller owns the dependency list: `path` is already a function of `deps`, so we skip the
    // lint rule and trust the caller to pass everything the path reads.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, version])

  return { data, error, reload, setError }
}
