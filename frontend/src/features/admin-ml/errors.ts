import { ApiError } from '../../api/errors'
import { errorMessage } from '../../app/errorMessage'
import { translate } from '../../i18n/store'

// Romanian text for the errors GET /api/v1/admin/ml/price-accuracy can give (the handler itself
// never fails: only auth and network errors reach the page).
export function metricsError(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.code) {
      case 'Http.401':
        return translate('metrics.error.Http.401')
      case 'Http.403':
        return translate('metrics.error.Http.403')
      case 'Network.Unreachable':
        return translate('common.networkUnreachable')
    }
  }
  return errorMessage(error)
}

export function priceAccuracyError(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.code) {
      case 'Http.401':
        return translate('priceAccuracy.error.Http.401')
      case 'Http.403':
        return translate('priceAccuracy.error.Http.403')
      case 'Network.Unreachable':
        return translate('common.networkUnreachable')
    }
  }
  return errorMessage(error)
}

// GET /api/v1/admin/ml/models/{model}/versions and /retraining/runs[/{id}]: only auth, network and server errors
// reach the page (the model names and page sizes it sends are always valid).
export function modelsError(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.code) {
      case 'Http.401':
        return translate('models.error.Http.401')
      case 'Http.403':
        return translate('models.error.Http.403')
      case 'Retraining.RunNotFound':
        return translate('models.error.RunNotFound')
      case 'Network.Unreachable':
        return translate('common.networkUnreachable')
    }
  }
  return errorMessage(error)
}

// What POST /api/v1/admin/ml/retraining answered, for the alert under the "Retrain" button.
// reasons: what each model is missing (400 NotEnoughExamples), already translated;
// detail: the server's own explanation, when it says more than the translated message (503).
export interface RetrainingStartError {
  message: string
  reasons: string[]
  detail: string | null
}

const NOT_ENOUGH_PREFIX = 'No model has enough feedback to be retrained.'

export function retrainingStartError(error: unknown): RetrainingStartError {
  if (error instanceof ApiError) {
    switch (error.code) {
      case 'Retraining.NotEnoughExamples':
        return {
          message: translate('models.error.NotEnoughExamples'),
          reasons: splitReasons(error.message.replace(NOT_ENOUGH_PREFIX, '')).map(translateReason),
          detail: null,
        }
      case 'Retraining.AlreadyRunning':
        return { message: translate('models.error.AlreadyRunning'), reasons: [], detail: null }
      case 'Retraining.Disabled':
        return { message: translate('models.error.Disabled'), reasons: [], detail: error.message }
      case 'Retraining.DispatchFailed':
        return { message: translate('models.error.DispatchFailed'), reasons: [], detail: error.message }
    }
  }
  return { message: modelsError(error), reasons: [], detail: null }
}

// POST /api/v1/admin/ml/models/{model}/versions/{id}/activate.
export function activateVersionError(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.code) {
      case 'ModelVersion.Unavailable':
        return translate('models.error.Unavailable')
      case 'ModelVersion.Rejected':
        return translate('models.error.Rejected')
      case 'ModelVersion.AlreadyActive':
        return translate('models.error.AlreadyActive')
      case 'ModelVersion.NotFound':
        return translate('models.error.VersionNotFound')
    }
    // The model could not be loaded: the API put the previous version back.
    if (error.status >= 500) return translate('models.error.ActivateFailed')
  }
  return modelsError(error)
}

const REASON_STARTS = ['Category:', 'Spam:']

// "Category: 3 new examples ... needed. Spam: 2 'spam' examples, ... needed." → one entry per model rule.
// A new entry starts at each word that begins with "Category:" or "Spam:"; the whitespace inside an entry is kept.
export function splitReasons(text: string): string[] {
  const reasons: string[] = []
  let space = ''
  // The words and the whitespace between them: [word, space, word, space, ..., word].
  text
    .trim()
    .split(/(\s+)/)
    .forEach((part, i) => {
      if (i % 2 === 1) space = part
      else if (reasons.length === 0 || REASON_STARTS.some((start) => part.startsWith(start))) reasons.push(part)
      else reasons[reasons.length - 1] += space + part
    })
  return reasons.filter((r) => r.length > 0)
}

// The API writes the eligibility rules in English (Domain/ModelVersions/RetrainingEligibility.cs);
// the known ones are shown in the page's language, anything else as the server wrote it.
export function translateReason(reason: string): string {
  const newExamples = /^(Category|Spam): (\d+) new examples since the last retraining, at least (\d+) needed\.$/.exec(reason)
  if (newExamples) {
    const model = newExamples[1] === 'Spam' ? translate('models.model.Spam') : translate('models.model.Category')
    return translate('models.reason.newExamples', { model, count: newExamples[2] ?? '', min: newExamples[3] ?? '' })
  }
  const spamLabel = /^Spam: (\d+) '([^']+)' examples, at least (\d+) needed\.$/.exec(reason)
  if (spamLabel) {
    const label = spamLabel[2] === 'spam' ? translate('models.label.spam') : translate('models.label.notSpam')
    return translate('models.reason.spamLabel', { count: spamLabel[1] ?? '', label, min: spamLabel[3] ?? '' })
  }
  const categoryTotal = /^Category: (\d+) examples, at least (\d+) needed\.$/.exec(reason)
  if (categoryTotal) {
    return translate('models.reason.categoryTotal', { count: categoryTotal[1] ?? '', min: categoryTotal[2] ?? '' })
  }
  return reason
}
