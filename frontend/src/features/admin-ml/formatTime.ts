import { formatDate } from '../../i18n/format'

// Local date and time, with seconds (a run can start and finish within a minute).
export function formatTime(iso: string): string {
  return formatDate(iso, {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  })
}
