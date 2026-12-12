import { useCallback, useEffect, useState } from 'react'
import { api } from '../../api/client'
import { isAbort } from '../../app/errorMessage'
import { auditLogError } from './errors'
import { NO_FILTERS, buildQuery, type Filters } from './auditLogQuery'
import type { GetAuditLogResponse } from './types'

// Filters live in component state, like the other admin pages (none of them keeps state in the URL).
// Each answer is kept with the request it belongs to (requestKey = query + reload counter), so
// "loading" is simply "the last answer is not for this request" — no flicker when a filter is
// applied and the previous page is already visible.
export function useAuditLog() {
  const [filters, setFilters] = useState<Filters>(NO_FILTERS)
  const [page, setPage] = useState(1)
  const [reloads, setReloads] = useState(0)
  const [result, setResult] = useState<{ key: string; data: GetAuditLogResponse } | null>(null)
  const [failure, setFailure] = useState<{ key: string; message: string } | null>(null)

  const rangeInvalid = filters.from !== '' && filters.to !== '' && filters.from > filters.to
  const query = buildQuery(filters, page)
  const requestKey = `${query}#${reloads}`

  useEffect(() => {
    if (rangeInvalid) return
    const controller = new AbortController()
    api
      .get<GetAuditLogResponse>(`/admin/audit-log?${query}`, { signal: controller.signal })
      .then((data) => {
        setResult({ key: requestKey, data })
        setFailure(null)
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setFailure({ key: requestKey, message: auditLogError(err) })
      })
    return () => controller.abort()
  }, [query, requestKey, rangeInvalid])

  const data = result?.data ?? null
  const error = failure?.key === requestKey ? failure.message : null
  const loading = !rangeInvalid && error === null && result?.key !== requestKey
  const hasFilters = filters.action !== '' || filters.targetType !== '' || filters.from !== '' || filters.to !== ''

  const change = useCallback((patch: Partial<Filters>) => {
    setFilters((f) => ({ ...f, ...patch }))
    setPage(1)
  }, [])

  const reset = useCallback(() => {
    setFilters(NO_FILTERS)
    setPage(1)
  }, [])

  const refresh = useCallback(() => setReloads((n) => n + 1), [])

  return { filters, page, setPage, data, error, loading, rangeInvalid, hasFilters, change, reset, refresh }
}
