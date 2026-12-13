// GET /api/v1/admin/metrics (Infrastructure/Observability/MetricsSnapshot.cs): an in-memory snapshot since
// the last server restart. averageMs and p95Ms are null for a route or model without timings yet.
export interface EndpointMetric {
  route: string
  requests: number
  errors: number
  averageMs: number | null
  p95Ms: number | null
  statusCodes: Record<string, number>
}

export interface MlPredictionMetric {
  model: string
  count: number
  averageMs: number | null
}

export interface MetricsResponse {
  endpoints: EndpointMetric[]
  mlPredictions: MlPredictionMetric[]
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
}

function count(value: unknown): number {
  return typeof value === 'number' && Number.isFinite(value) ? value : 0
}

function ms(value: unknown): number | null {
  return typeof value === 'number' && Number.isFinite(value) ? value : null
}

function codes(value: unknown): Record<string, number> {
  if (!isObject(value)) return {}
  return Object.fromEntries(Object.entries(value).filter(([, n]) => typeof n === 'number' && Number.isFinite(n))) as Record<string, number>
}

// The body as the page can draw it, or null when it is not a metrics snapshot at all (an HTML page,
// another shape after a deploy, nothing). Rows without a name are dropped, missing numbers count as 0.
export function parseMetrics(body: unknown): MetricsResponse | null {
  if (!isObject(body) || !Array.isArray(body.endpoints)) return null
  const endpoints = body.endpoints.filter(isObject).flatMap((row): EndpointMetric[] =>
    typeof row.route === 'string'
      ? [
          {
            route: row.route,
            requests: count(row.requests),
            errors: count(row.errors),
            averageMs: ms(row.averageMs),
            p95Ms: ms(row.p95Ms),
            statusCodes: codes(row.statusCodes),
          },
        ]
      : [],
  )
  const predictions = Array.isArray(body.mlPredictions) ? body.mlPredictions : []
  const mlPredictions = predictions
    .filter(isObject)
    .flatMap((row): MlPredictionMetric[] =>
      typeof row.model === 'string' ? [{ model: row.model, count: count(row.count), averageMs: ms(row.averageMs) }] : [],
    )
  return { endpoints, mlPredictions }
}
