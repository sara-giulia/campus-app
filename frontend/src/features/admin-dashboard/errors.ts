import { ApiError } from '../../api/errors'
import { errorMessage } from '../../app/errorMessage'
import { translate } from '../../i18n/store'

// The errors GET /api/v1/admin/dashboard can give, in the page's language. The page only sends
// today / 7d / 30d, so Dashboard.InvalidPeriod should not happen; it is handled anyway.
export function dashboardError(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.code) {
      case 'Http.401':
        return translate('dashboard.error.Http.401')
      case 'Http.403':
        return translate('dashboard.error.Http.403')
      case 'Dashboard.InvalidPeriod':
        return translate('dashboard.error.InvalidPeriod')
      case 'Network.Unreachable':
        return translate('common.networkUnreachable')
    }
  }
  return errorMessage(error)
}
