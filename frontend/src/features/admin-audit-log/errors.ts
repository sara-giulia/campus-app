import { ApiError } from '../../api/errors'
import { errorMessage } from '../../app/errorMessage'
import { translate } from '../../i18n/store'

// Text for the errors GET /api/v1/admin/audit-log can give (GetAuditLogHandler validation, auth, network).
// Anything else goes to the shared errorMessage.
export function auditLogError(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.code) {
      case 'Http.401':
        return translate('auditLog.error.Http.401')
      case 'Http.403':
        return translate('auditLog.error.Http.403')
      case 'AuditLog.InvalidPage':
      case 'AuditLog.InvalidPageSize':
        return translate('auditLog.error.InvalidPage')
      case 'AuditLog.InvalidAction':
      case 'AuditLog.InvalidTargetType':
        return translate('auditLog.error.InvalidFilter')
      case 'AuditLog.InvalidRange':
        return translate('auditLog.error.InvalidRange')
      case 'Network.Unreachable':
        return translate('common.networkUnreachable')
    }
  }
  return errorMessage(error)
}
