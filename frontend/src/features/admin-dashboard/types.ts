import type { TKey } from '../../i18n/ro'
import type { MlModel, ModelVersionStatus, RetrainingRunStatus, RetrainingStage } from '../admin-ml/modelTypes'

// Shape of GET /api/v1/admin/dashboard. Mirrors
// src/CampusMarket.Api/Features/Admin/Dashboard/GetDashboard/GetDashboardResponse.cs; enums are serialized by name.

export const PERIODS = ['today', '7d', '30d'] as const
export type DashboardPeriod = (typeof PERIODS)[number]
export const DEFAULT_PERIOD: DashboardPeriod = '7d'

export const PERIOD_LABELS: Record<DashboardPeriod, TKey> = {
  today: 'dashboard.period.today',
  '7d': 'dashboard.period.7d',
  '30d': 'dashboard.period.30d',
}

export type HealthStatus = 'Healthy' | 'Degraded' | 'Unhealthy'

export const HEALTH_LABELS: Record<HealthStatus, TKey> = {
  Healthy: 'dashboard.health.Healthy',
  Degraded: 'dashboard.health.Degraded',
  Unhealthy: 'dashboard.health.Unhealthy',
}

export const HEALTH_TONES: Record<HealthStatus, 'success' | 'warning' | 'danger'> = {
  Healthy: 'success',
  Degraded: 'warning',
  Unhealthy: 'danger',
}

export interface DashboardListings {
  byStatus: {
    draft: number
    active: number
    reserved: number
    sold: number
    hidden: number
    expired: number
  }
  new: number
  promotedNow: number
}

export interface DashboardMembers {
  total: number
  new: number
  suspendedNow: number
  admins: number
}

export interface DashboardReports {
  pendingListingReports: number
  reportedListingsPending: number
  pendingMemberReports: number
  reportedMembersPending: number
  newInPeriod: number
}

export interface DashboardMessages {
  sent: number
  suspicious: number
  newConversations: number
}

export interface DashboardTrade {
  sales: number
  salesTotal: number
  activeReservations: number
  newReservations: number
  pendingOffers: number
  newOffers: number
  acceptedOffers: number
}

export interface DashboardCollected {
  currency: string
  amountMinor: number
}

export interface DashboardPayments {
  pending: number
  succeeded: number
  failed: number
  collected: DashboardCollected[]
}

export interface DashboardReviews {
  count: number
  averageRating: number | null
}

export interface DashboardActiveVersion {
  model: MlModel
  version: number
  status: ModelVersionStatus
  activatedAt: string | null
}

export interface DashboardRetrainingRun {
  id: string
  status: RetrainingRunStatus
  stage: RetrainingStage | null
  progress: number
  requestedAt: string
  finishedAt: string | null
}

export interface DashboardMl {
  activeVersions: DashboardActiveVersion[]
  lastRetraining: DashboardRetrainingRun | null
}

export interface DashboardHealthCheck {
  name: string
  status: HealthStatus
}

// Since the API started, not per period.
export interface DashboardSystem {
  health: HealthStatus
  checks: DashboardHealthCheck[]
  requestsSinceStart: number
  errorsSinceStart: number
  errorRate: number
}

export interface DashboardResponse {
  period: DashboardPeriod
  from: string
  to: string
  generatedAt: string
  listings: DashboardListings
  members: DashboardMembers
  reports: DashboardReports
  messages: DashboardMessages
  trade: DashboardTrade
  payments: DashboardPayments
  reviews: DashboardReviews
  ml: DashboardMl
  system: DashboardSystem
}
