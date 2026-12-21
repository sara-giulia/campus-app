import { describe, expect, it } from 'vitest'
import { t } from '../../test/render'
import { OFFER_STATUS_LABELS } from './types'

describe('OFFER_STATUS_LABELS', () => {
  it.each(['Pending', 'Accepted', 'Rejected', 'Countered', 'Withdrawn'] as const)(
    'given the status %s when read then returns the translated label for it',
    (status) => {
      expect(OFFER_STATUS_LABELS[status]).toBe(t(`offers.status.${status}` as never))
    },
  )
})
