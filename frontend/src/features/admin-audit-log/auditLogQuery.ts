import type { AuditActorRole } from './types'

export const PAGE_SIZE = 20

export interface Filters {
  action: string
  targetType: string
  // "YYYY-MM-DD" from <input type="date">, both inclusive, in the browser's time zone.
  from: string
  to: string
}

export const NO_FILTERS: Filters = { action: '', targetType: '', from: '', to: '' }

export const ROLE_TONES: Record<AuditActorRole, 'neutral' | 'accent' | 'warning'> = {
  Member: 'neutral',
  Admin: 'accent',
  System: 'warning',
}

// "2026-11-30" → that day's local midnight (or its last millisecond), as an ISO moment for the API.
export function localDayBound(day: string, end: boolean): string {
  const [year = 0, month = 1, dayOfMonth = 1] = day.split('-').map(Number)
  const date = end
    ? new Date(year, month - 1, dayOfMonth, 23, 59, 59, 999)
    : new Date(year, month - 1, dayOfMonth)
  return date.toISOString()
}

export function buildQuery(filters: Filters, page: number): string {
  const params = new URLSearchParams()
  params.set('page', String(page))
  params.set('pageSize', String(PAGE_SIZE))
  if (filters.action) params.set('action', filters.action)
  if (filters.targetType) params.set('targetType', filters.targetType)
  if (filters.from) params.set('from', localDayBound(filters.from, false))
  if (filters.to) params.set('to', localDayBound(filters.to, true))
  return params.toString()
}
