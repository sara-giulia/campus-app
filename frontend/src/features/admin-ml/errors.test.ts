import { describe, expect, it } from 'vitest'
import { ApiError } from '../../api/errors'
import { t } from '../../test/render'
import { activateVersionError, metricsError, modelsError, priceAccuracyError, retrainingStartError, splitReasons, translateReason } from './errors'

describe('metricsError', () => {
  it.each([
    ['Http.401', t('metrics.error.Http.401')],
    ['Http.403', t('metrics.error.Http.403')],
    ['Network.Unreachable', t('common.networkUnreachable')],
  ])('given ApiError with code %s when mapped then returns the translated text', (code, text) => {
    expect(metricsError(new ApiError(400, code, ''))).toBe(text)
  })

  it('given an unknown error when mapped then falls back to the shared errorMessage', () => {
    expect(metricsError(new Error('boom'))).toBe(t('common.unexpectedError'))
  })

  it('given an unknown ApiError code when mapped then falls back to its message', () => {
    expect(metricsError(new ApiError(500, 'Other', 'oops'))).toBe('oops')
  })
})

describe('priceAccuracyError', () => {
  it.each([
    ['Http.401', t('priceAccuracy.error.Http.401')],
    ['Http.403', t('priceAccuracy.error.Http.403')],
    ['Network.Unreachable', t('common.networkUnreachable')],
  ])('given ApiError with code %s when mapped then returns the translated text', (code, text) => {
    expect(priceAccuracyError(new ApiError(400, code, ''))).toBe(text)
  })

  it('given an unknown error when mapped then falls back to the shared errorMessage', () => {
    expect(priceAccuracyError(new ApiError(500, 'Other', 'oops'))).toBe('oops')
  })

  it('given a non-ApiError when mapped then falls back to the shared errorMessage', () => {
    expect(priceAccuracyError(new Error('boom'))).toBe(t('common.unexpectedError'))
  })
})

describe('modelsError', () => {
  it.each([
    ['Http.401', t('models.error.Http.401')],
    ['Http.403', t('models.error.Http.403')],
    ['Retraining.RunNotFound', t('models.error.RunNotFound')],
    ['Network.Unreachable', t('common.networkUnreachable')],
  ])('given ApiError with code %s when mapped then returns the translated text', (code, text) => {
    expect(modelsError(new ApiError(400, code, ''))).toBe(text)
  })

  it('given an unknown ApiError code when mapped then falls back to its message', () => {
    expect(modelsError(new ApiError(500, 'Other', 'oops'))).toBe('oops')
  })

  it('given a non-ApiError when mapped then falls back to the shared errorMessage', () => {
    expect(modelsError(new Error('boom'))).toBe(t('common.unexpectedError'))
  })
})

describe('retrainingStartError', () => {
  it('given Retraining.NotEnoughExamples when mapped then returns the translated message and splits the reasons', () => {
    const detail = 'No model has enough feedback to be retrained. Category: 3 new examples since the last retraining, at least 10 needed.'

    const result = retrainingStartError(new ApiError(400, 'Retraining.NotEnoughExamples', detail))

    expect(result.message).toBe(t('models.error.NotEnoughExamples'))
    expect(result.reasons.length).toBeGreaterThan(0)
    expect(result.detail).toBeNull()
  })

  it('given Retraining.AlreadyRunning when mapped then returns the translated message', () => {
    expect(retrainingStartError(new ApiError(409, 'Retraining.AlreadyRunning', ''))).toEqual({
      message: t('models.error.AlreadyRunning'),
      reasons: [],
      detail: null,
    })
  })

  it('given Retraining.Disabled when mapped then returns the message and the server detail', () => {
    expect(retrainingStartError(new ApiError(503, 'Retraining.Disabled', 'config missing'))).toEqual({
      message: t('models.error.Disabled'),
      reasons: [],
      detail: 'config missing',
    })
  })

  it('given Retraining.DispatchFailed when mapped then returns the message and the server detail', () => {
    expect(retrainingStartError(new ApiError(502, 'Retraining.DispatchFailed', 'network to github'))).toEqual({
      message: t('models.error.DispatchFailed'),
      reasons: [],
      detail: 'network to github',
    })
  })

  it('given an unknown error when mapped then falls back to the models error', () => {
    expect(retrainingStartError(new Error('boom'))).toEqual({ message: t('common.unexpectedError'), reasons: [], detail: null })
  })
})

describe('activateVersionError', () => {
  it.each([
    ['ModelVersion.Unavailable', t('models.error.Unavailable')],
    ['ModelVersion.Rejected', t('models.error.Rejected')],
    ['ModelVersion.AlreadyActive', t('models.error.AlreadyActive')],
    ['ModelVersion.NotFound', t('models.error.VersionNotFound')],
  ])('given ApiError with code %s when mapped then returns the translated text', (code, text) => {
    expect(activateVersionError(new ApiError(400, code, ''))).toBe(text)
  })

  it('given a 5xx error with another code when mapped then returns the generic activate failed message', () => {
    expect(activateVersionError(new ApiError(500, 'Server.Oops', ''))).toBe(t('models.error.ActivateFailed'))
  })

  it('given a 4xx error with an unknown code when mapped then falls back to the models error', () => {
    expect(activateVersionError(new ApiError(400, 'Other', 'oops'))).toBe('oops')
  })

  it('given a non-ApiError when mapped then falls back to the shared errorMessage', () => {
    expect(activateVersionError(new Error('boom'))).toBe(t('common.unexpectedError'))
  })
})

describe('splitReasons', () => {
  it('given a single category reason when split then returns one entry', () => {
    expect(splitReasons(' Category: 3 new examples since the last retraining, at least 10 needed. ')).toEqual([
      'Category: 3 new examples since the last retraining, at least 10 needed.',
    ])
  })

  it('given two reasons when split then returns them as two entries', () => {
    const text = 'Category: 3 new examples since the last retraining, at least 10 needed. Spam: 2 spam examples, at least 5 needed.'

    expect(splitReasons(text)).toEqual(['Category: 3 new examples since the last retraining, at least 10 needed.', 'Spam: 2 spam examples, at least 5 needed.'])
  })

  it('given an empty string when split then returns an empty list', () => {
    expect(splitReasons('')).toEqual([])
  })
})

describe('translateReason', () => {
  it('given a category new-examples reason when translated then returns the translated text', () => {
    const text = translateReason('Category: 3 new examples since the last retraining, at least 10 needed.')

    expect(text).not.toBe('Category: 3 new examples since the last retraining, at least 10 needed.')
  })

  it('given a spam label reason when translated then returns the translated text', () => {
    const text = translateReason("Spam: 2 'spam' examples, at least 5 needed.")

    expect(text).not.toBe("Spam: 2 'spam' examples, at least 5 needed.")
  })

  it('given a spam not-spam label reason when translated then returns the translated text', () => {
    const text = translateReason("Spam: 1 'not-spam' examples, at least 5 needed.")

    expect(text).not.toBe("Spam: 1 'not-spam' examples, at least 5 needed.")
  })

  it('given a category total reason when translated then returns the translated text', () => {
    const text = translateReason('Category: 50 examples, at least 100 needed.')

    expect(text).not.toBe('Category: 50 examples, at least 100 needed.')
  })

  it('given an unknown reason when translated then returns it unchanged', () => {
    expect(translateReason('Something else.')).toBe('Something else.')
  })

  it('given a spam new-examples reason when translated then returns the translated text for the spam model', () => {
    const text = translateReason('Spam: 7 new examples since the last retraining, at least 10 needed.')

    expect(text).not.toBe('Spam: 7 new examples since the last retraining, at least 10 needed.')
  })
})
