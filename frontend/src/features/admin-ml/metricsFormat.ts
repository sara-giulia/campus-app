import { formatNumber } from '../../i18n/format'
import type { EndpointMetric } from './metricsResponse'

// Error rate (0..1) at or above which a row is shown as a problem.
export const HIGH_ERROR_RATE = 0.05

// Route keys look like "OPTIONS /api/v1/listings".
export function isOptionsRoute(route: string): boolean {
  return route.toUpperCase().startsWith('OPTIONS')
}

export function errorRate(row: EndpointMetric): number {
  return row.requests === 0 ? 0 : row.errors / row.requests
}

export function formatMs(value: number | null): string {
  if (value === null) return '—'
  return `${formatNumber(value, { maximumFractionDigits: 1 })} ms`
}

export function formatRate(rate: number): string {
  return `${formatNumber(rate * 100, { maximumFractionDigits: 1 })}%`
}
