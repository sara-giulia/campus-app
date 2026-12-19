import { describe, expect, it } from 'vitest'
import { t } from '../../test/render'
import { kindLabel } from './labels'

describe('kindLabel', () => {
  it.each(['Dorm', 'Faculty', 'Library', 'Other'] as const)('given the kind %s when called then returns its translated label', (kind) => {
    expect(kindLabel(kind)).toBe(t(`pickupPoints.kind.${kind}` as never))
  })
})
