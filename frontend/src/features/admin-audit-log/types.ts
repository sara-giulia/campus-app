import type { TKey } from '../../i18n/ro'

// Shapes of GET /api/v1/admin/audit-log. Mirrors
// src/CampusMarket.Api/Features/AuditLog/GetAuditLog/GetAuditLogResponse.cs and the enums in
// src/CampusMarket.Api/Domain/AuditLog/ (serialized by name).

export const AUDIT_ACTIONS = [
  // Moderation
  'ListingHidden',
  'ListingReportsDismissed',
  'MemberReportsDismissed',
  'MemberSuspended',
  'MemberSuspensionLifted',
  // Catalogue administration
  'CategoryUpdated',
  'PickupPointCreated',
  'PickupPointUpdated',
  // Security
  'MemberDeleted',
  'PasswordChanged',
  'PasswordReset',
  'TwoFactorEnabled',
  'TwoFactorDisabled',
  'GoogleAccountCreated',
  'AccountLocked',
  // Payments (Stripe promotion)
  'PromotionCheckoutStarted',
  'PaymentSucceeded',
  'PaymentFailed',
  'PaymentSucceededPromotionNotApplied',
  // ML models
  'ModelVersionActivated',
  'ModelRetrainingStarted',
  'ModelVersionAccepted',
  'ModelVersionRejected',
] as const
export type AuditAction = (typeof AUDIT_ACTIONS)[number]

export const AUDIT_TARGET_TYPES = ['Listing', 'Member', 'Category', 'PickupPoint', 'Payment', 'ModelVersion', 'RetrainingRun'] as const
export type AuditTargetType = (typeof AUDIT_TARGET_TYPES)[number]

export type AuditActorRole = 'Member' | 'Admin' | 'System'

export interface AuditLogItem {
  id: string
  occurredAt: string
  // null for the System (Stripe webhook).
  actorId: string | null
  // The member's current name; null for the System or when the member was deleted.
  actorName: string | null
  actorRole: AuditActorRole
  action: AuditAction
  targetType: AuditTargetType
  targetId: string
  details: string | null
}

export interface GetAuditLogResponse {
  items: AuditLogItem[]
  totalCount: number
  page: number
  pageSize: number
  totalPages: number
}

// The actions grouped as in the AuditAction enum, for the <optgroup>s of the filter.
export const AUDIT_ACTION_GROUPS: { label: TKey; actions: AuditAction[] }[] = [
  {
    label: 'auditLog.group.moderation',
    actions: ['ListingHidden', 'ListingReportsDismissed', 'MemberReportsDismissed', 'MemberSuspended', 'MemberSuspensionLifted'],
  },
  { label: 'auditLog.group.catalogue', actions: ['CategoryUpdated', 'PickupPointCreated', 'PickupPointUpdated'] },
  {
    label: 'auditLog.group.security',
    actions: ['MemberDeleted', 'PasswordChanged', 'PasswordReset', 'TwoFactorEnabled', 'TwoFactorDisabled', 'GoogleAccountCreated', 'AccountLocked'],
  },
  {
    label: 'auditLog.group.payments',
    actions: ['PromotionCheckoutStarted', 'PaymentSucceeded', 'PaymentFailed', 'PaymentSucceededPromotionNotApplied'],
  },
  {
    label: 'auditLog.group.ml',
    actions: ['ModelVersionActivated', 'ModelRetrainingStarted', 'ModelVersionAccepted', 'ModelVersionRejected'],
  },
]

export const ACTION_LABELS: Record<AuditAction, TKey> = {
  ListingHidden: 'auditLog.action.ListingHidden',
  ListingReportsDismissed: 'auditLog.action.ListingReportsDismissed',
  MemberReportsDismissed: 'auditLog.action.MemberReportsDismissed',
  MemberSuspended: 'auditLog.action.MemberSuspended',
  MemberSuspensionLifted: 'auditLog.action.MemberSuspensionLifted',
  CategoryUpdated: 'auditLog.action.CategoryUpdated',
  PickupPointCreated: 'auditLog.action.PickupPointCreated',
  PickupPointUpdated: 'auditLog.action.PickupPointUpdated',
  MemberDeleted: 'auditLog.action.MemberDeleted',
  PasswordChanged: 'auditLog.action.PasswordChanged',
  PasswordReset: 'auditLog.action.PasswordReset',
  TwoFactorEnabled: 'auditLog.action.TwoFactorEnabled',
  TwoFactorDisabled: 'auditLog.action.TwoFactorDisabled',
  GoogleAccountCreated: 'auditLog.action.GoogleAccountCreated',
  AccountLocked: 'auditLog.action.AccountLocked',
  PromotionCheckoutStarted: 'auditLog.action.PromotionCheckoutStarted',
  PaymentSucceeded: 'auditLog.action.PaymentSucceeded',
  PaymentFailed: 'auditLog.action.PaymentFailed',
  PaymentSucceededPromotionNotApplied: 'auditLog.action.PaymentSucceededPromotionNotApplied',
  ModelVersionActivated: 'auditLog.action.ModelVersionActivated',
  ModelRetrainingStarted: 'auditLog.action.ModelRetrainingStarted',
  ModelVersionAccepted: 'auditLog.action.ModelVersionAccepted',
  ModelVersionRejected: 'auditLog.action.ModelVersionRejected',
}

export const TARGET_TYPE_LABELS: Record<AuditTargetType, TKey> = {
  Listing: 'auditLog.target.Listing',
  Member: 'auditLog.target.Member',
  Category: 'auditLog.target.Category',
  PickupPoint: 'auditLog.target.PickupPoint',
  Payment: 'auditLog.target.Payment',
  ModelVersion: 'auditLog.target.ModelVersion',
  RetrainingRun: 'auditLog.target.RetrainingRun',
}

export const ROLE_LABELS: Record<AuditActorRole, TKey> = {
  Member: 'auditLog.role.Member',
  Admin: 'auditLog.role.Admin',
  System: 'auditLog.role.System',
}
