import { useCallback, useEffect, useMemo, useState } from 'react'
import { api } from '../../api/client'
import { isAbort } from '../../app/errorMessage'
import { translate } from '../../i18n/store'
import { metricsError } from './errors'
import type { SortKey } from './MetricsCommon'
import { isOptionsRoute } from './metricsFormat'
import { parseMetrics, type MetricsResponse } from './metricsResponse'

// GET /admin/metrics with a refresh button. Sorting and the OPTIONS filter live on the client
// (each row has requests, errors and p95Ms). The parse step is defensive so a body that is not
// the expected shape becomes a clean message, not a crash. Returns the data, the sorted and
// filtered view, the current sort key, the loading flag, any error and the controls.
export function useAdminMetrics() {
  const [data, setData] = useState<MetricsResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [sortKey, setSortKey] = useState<SortKey>('requests')
  const [reloads, setReloads] = useState(0)
  const [showOptions, setShowOptions] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<unknown>('/admin/metrics', { signal: controller.signal })
      .then((body) => {
        // A body that is not a snapshot is an error message, never a crash.
        const result = parseMetrics(body)
        setData(result)
        setError(result === null ? translate('metrics.error.unexpected') : null)
        setLoading(false)
      })
      .catch((err: unknown) => {
        if (isAbort(err)) return
        setError(metricsError(err))
        setLoading(false)
      })
    return () => controller.abort()
  }, [reloads])

  const refresh = useCallback(() => {
    setLoading(true)
    setReloads((n) => n + 1)
  }, [])

  const sorted = useMemo(
    () =>
      data
        ? data.endpoints
            .filter((e) => showOptions || !isOptionsRoute(e.route))
            .sort((a, b) => (b[sortKey] ?? -1) - (a[sortKey] ?? -1))
        : [],
    [data, sortKey, showOptions],
  )

  return { data, error, loading, sortKey, setSortKey, refresh, showOptions, setShowOptions, sorted }
}
