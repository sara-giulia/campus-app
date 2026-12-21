import { describe, expect, it } from 'vitest'
import {
  ML_MODELS,
  MODEL_LABELS,
  RUN_STATUS_LABELS,
  RUN_STATUS_TONES,
  STAGE_LABELS,
  VERSION_STATUS_LABELS,
  VERSION_STATUS_TONES,
  isOpenRun,
  readMetrics,
  type RetrainingRunItem,
  type VersionMetrics,
} from './modelTypes'

function run(overrides: Partial<RetrainingRunItem> = {}): RetrainingRunItem {
  return {
    id: 'r-1',
    status: 'Queued',
    stage: null,
    progress: 0,
    requestedBy: 'u-1',
    requestedAt: '2026-01-01T10:00:00Z',
    startedAt: null,
    finishedAt: null,
    error: null,
    exampleCounts: {},
    models: [],
    versions: null,
    ...overrides,
  }
}

describe('modelTypes constants', () => {
  it('given ML_MODELS when read then contains Category and Spam', () => {
    expect(ML_MODELS).toEqual(['Category', 'Spam'])
  })

  it('given MODEL_LABELS when read then maps each model to a translation key', () => {
    expect(MODEL_LABELS).toEqual({ Category: 'models.model.Category', Spam: 'models.model.Spam' })
  })

  it.each(['Queued', 'Running', 'Succeeded', 'Failed', 'Interrupted'] as const)(
    'given RUN_STATUS_LABELS and %s when read then maps to a translation key',
    (status) => {
      expect(RUN_STATUS_LABELS[status]).toMatch(/^models\.runStatus\./)
    },
  )

  it.each([
    ['Queued', 'neutral'],
    ['Running', 'accent'],
    ['Succeeded', 'success'],
    ['Failed', 'danger'],
    ['Interrupted', 'warning'],
  ] as const)('given RUN_STATUS_TONES and %s when read then maps to %s', (status, tone) => {
    expect(RUN_STATUS_TONES[status]).toBe(tone)
  })

  it.each(['Loading', 'TrainingCategory', 'EvaluatingCategory', 'TrainingSpam', 'EvaluatingSpam', 'Saving'] as const)(
    'given STAGE_LABELS and %s when read then maps to a translation key',
    (stage) => {
      expect(STAGE_LABELS[stage]).toMatch(/^models\.stage\./)
    },
  )

  it.each(['BuiltIn', 'Accepted', 'Rejected'] as const)('given VERSION_STATUS_LABELS and %s when read then maps to a translation key', (status) => {
    expect(VERSION_STATUS_LABELS[status]).toMatch(/^models\.versionStatus\./)
  })

  it.each([
    ['BuiltIn', 'neutral'],
    ['Accepted', 'success'],
    ['Rejected', 'danger'],
  ] as const)('given VERSION_STATUS_TONES and %s when read then maps to %s', (status, tone) => {
    expect(VERSION_STATUS_TONES[status]).toBe(tone)
  })
})

describe('isOpenRun', () => {
  it('given null when checked then returns false', () => {
    expect(isOpenRun(null)).toBe(false)
  })

  it.each(['Queued', 'Running'] as const)('given a %s run when checked then returns true', (status) => {
    expect(isOpenRun(run({ status }))).toBe(true)
  })

  it.each(['Succeeded', 'Failed', 'Interrupted'] as const)('given a %s run when checked then returns false', (status) => {
    expect(isOpenRun(run({ status }))).toBe(false)
  })
})

describe('readMetrics', () => {
  it('given null when read then returns null', () => {
    expect(readMetrics(null)).toBeNull()
  })

  it('given a non-object when read then returns null', () => {
    expect(readMetrics('json')).toBeNull()
  })

  it('given a missing current when read then returns null', () => {
    expect(readMetrics({ candidate: {} })).toBeNull()
  })

  it('given a missing candidate when read then returns null', () => {
    expect(readMetrics({ current: { versionId: 'v-1', version: 1, evaluation: { validation: {}, external: {} } } })).toBeNull()
  })

  it('given a well-shaped metrics when read then returns the typed object', () => {
    const metrics: VersionMetrics = {
      current: {
        versionId: 'v-1',
        version: 1,
        evaluation: {
          validation: { microAccuracy: 0.9, macroF1: 0.8, f1AtThreshold: 0, falsePositives: 0, falseNegatives: 0 },
          external: { microAccuracy: 0.9, macroF1: 0.8, f1AtThreshold: 0, falsePositives: 0, falseNegatives: 0 },
        },
      },
      candidate: {
        validation: { microAccuracy: 0.92, macroF1: 0.81, f1AtThreshold: 0, falsePositives: 0, falseNegatives: 0 },
        external: { microAccuracy: 0.9, macroF1: 0.8, f1AtThreshold: 0, falsePositives: 0, falseNegatives: 0 },
      },
    }

    expect(readMetrics(metrics)).toBe(metrics)
  })
})
