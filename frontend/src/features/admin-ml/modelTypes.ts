import type { TKey } from '../../i18n/ro'

// Shapes of the model retraining and version endpoints under /api/v1/admin/ml. Mirrors
// src/CampusMarket.Api/Features/Admin/Retraining (RetrainingRunItem.cs, GetRetrainingRunsQuery.cs) and
// src/CampusMarket.Api/Features/Admin/ModelVersions (GetModelVersionsResponse.cs); enums are serialized by name.

export const ML_MODELS = ['Category', 'Spam'] as const
export type MlModel = (typeof ML_MODELS)[number]

export type RetrainingRunStatus = 'Queued' | 'Running' | 'Succeeded' | 'Failed' | 'Interrupted'

export type RetrainingStage =
  | 'Loading'
  | 'TrainingCategory'
  | 'EvaluatingCategory'
  | 'TrainingSpam'
  | 'EvaluatingSpam'
  | 'Saving'

export type ModelVersionStatus = 'BuiltIn' | 'Accepted' | 'Rejected'

// Null (or missing): the version does not set it and appsettings applies (BuiltIn versions).
export interface ModelSettings {
  threshold?: number | null
  minConfidence?: number | null
}

// One model of a run: trained, or skipped with the reason. Empty while the run is Queued.
export interface RetrainingRunModel {
  model: MlModel
  trained: boolean
  skipReason: string | null
}

// A version the run produced (only in GET /runs/{id}, once the run Succeeded).
export interface RetrainingRunVersion {
  id: string
  model: MlModel
  version: number
  status: ModelVersionStatus
  isActive: boolean
  settings: ModelSettings
  gateReasons: string[]
}

export interface RetrainingRunItem {
  id: string
  status: RetrainingRunStatus
  stage: RetrainingStage | null
  progress: number
  requestedBy: string
  requestedAt: string
  startedAt: string | null
  finishedAt: string | null
  error: string | null
  exampleCounts: unknown
  models: RetrainingRunModel[]
  versions?: RetrainingRunVersion[] | null
}

export interface GetRetrainingRunsResponse {
  items: RetrainingRunItem[]
  totalCount: number
  page: number
  pageSize: number
  totalPages: number
}

export interface StartRetrainingResponse {
  runId: string
}

export interface ModelVersionItem {
  id: string
  version: number
  status: ModelVersionStatus
  isActive: boolean
  // false only for a BuiltIn version whose model file is no longer shipped (it cannot be activated).
  available: boolean
  runId: string | null
  createdAt: string
  // Member id; null for the system (BuiltIn).
  createdBy: string | null
  algorithm: string
  settings: ModelSettings
  // The JSON the retraining saved (see VersionMetrics); null for BuiltIn.
  metrics: unknown
  gateReasons: string[]
  trainRowCount: number | null
  feedbackRowCount: number | null
  activatedAt: string | null
  activatedBy: string | null
}

export interface GetModelVersionsResponse {
  model: MlModel
  activeVersionId: string | null
  loadedVersionId: string | null
  versions: ModelVersionItem[]
}

// ModelVersion.Metrics as written by Infrastructure/ML/Retraining/RetrainingRunner.cs:
// { current: { versionId, version, evaluation }, candidate, feedback }. Only the fields the page shows.
interface CategorySetMetrics {
  microAccuracy: number
  macroF1: number
}

interface SpamSetMetrics {
  auc?: number | null
  f1AtThreshold: number
  falsePositives: number
  falseNegatives: number
}

interface Evaluation {
  validation: CategorySetMetrics & SpamSetMetrics
  external: CategorySetMetrics & SpamSetMetrics
}

export interface VersionMetrics {
  current: { versionId: string; version: number; evaluation: Evaluation }
  candidate: Evaluation
}

export function isOpenRun(run: RetrainingRunItem | null): boolean {
  return run !== null && (run.status === 'Queued' || run.status === 'Running')
}

// The metrics JSON is free-form on the API side: use it only when it has the expected shape.
export function readMetrics(metrics: unknown): VersionMetrics | null {
  if (typeof metrics !== 'object' || metrics === null) return null
  const candidateMetrics = metrics as Partial<VersionMetrics>
  if (!candidateMetrics.current?.evaluation?.validation || !candidateMetrics.current.evaluation.external) return null
  if (!candidateMetrics.candidate?.validation || !candidateMetrics.candidate.external) return null
  return candidateMetrics as VersionMetrics
}

export const MODEL_LABELS: Record<MlModel, TKey> = {
  Category: 'models.model.Category',
  Spam: 'models.model.Spam',
}

export const RUN_STATUS_LABELS: Record<RetrainingRunStatus, TKey> = {
  Queued: 'models.runStatus.Queued',
  Running: 'models.runStatus.Running',
  Succeeded: 'models.runStatus.Succeeded',
  Failed: 'models.runStatus.Failed',
  Interrupted: 'models.runStatus.Interrupted',
}

export const RUN_STATUS_TONES: Record<RetrainingRunStatus, 'neutral' | 'accent' | 'success' | 'warning' | 'danger'> = {
  Queued: 'neutral',
  Running: 'accent',
  Succeeded: 'success',
  Failed: 'danger',
  Interrupted: 'warning',
}

export const STAGE_LABELS: Record<RetrainingStage, TKey> = {
  Loading: 'models.stage.Loading',
  TrainingCategory: 'models.stage.TrainingCategory',
  EvaluatingCategory: 'models.stage.EvaluatingCategory',
  TrainingSpam: 'models.stage.TrainingSpam',
  EvaluatingSpam: 'models.stage.EvaluatingSpam',
  Saving: 'models.stage.Saving',
}

export const VERSION_STATUS_LABELS: Record<ModelVersionStatus, TKey> = {
  BuiltIn: 'models.versionStatus.BuiltIn',
  Accepted: 'models.versionStatus.Accepted',
  Rejected: 'models.versionStatus.Rejected',
}

export const VERSION_STATUS_TONES: Record<ModelVersionStatus, 'neutral' | 'success' | 'danger'> = {
  BuiltIn: 'neutral',
  Accepted: 'success',
  Rejected: 'danger',
}

// GET /api/v1/admin/ml/models (src/CampusMarket.Api/Features/Admin/ModelCatalog/GetMlModels/GetMlModelsResponse.cs):
// every ML model of the API, read-only. Algorithm, trainedAt and metrics come from the model's metadata .json and
// are null/empty when there is none (the two ONNX models).
export type MlModelKey =
  | 'Category'
  | 'Spam'
  | 'MessageSpam'
  | 'PriceRegression'
  | 'SimilarListings'
  | 'PhotoCategory'
  | 'SemanticSearch'

export interface MlModelMetricItem {
  // The name in the metadata .json: f1AtThreshold, auc, precision, mae, mape, r2, precisionAt5, ...
  name: string
  value: number
}

export interface MlModelItem {
  key: MlModelKey
  file: string
  loaded: boolean
  retrainable: boolean
  algorithm: string | null
  trainedAt: string | null
  metrics: MlModelMetricItem[]
}

export interface GetMlModelsResponse {
  items: MlModelItem[]
}
