import { describe, expect, it } from 'vitest'
import { applyLanguage } from '../../i18n/store'
import { LISTING_STATUS_LABELS, RESERVATION_STATUS_LABELS } from './types'

describe('LISTING_STATUS_LABELS', () => {
  it('has a non-empty label for every listing status', () => {
    applyLanguage('ro')
    expect(LISTING_STATUS_LABELS.Draft).toBeTruthy()
    expect(LISTING_STATUS_LABELS.Active).toBeTruthy()
    expect(LISTING_STATUS_LABELS.Reserved).toBeTruthy()
    expect(LISTING_STATUS_LABELS.Sold).toBeTruthy()
    expect(LISTING_STATUS_LABELS.Hidden).toBeTruthy()
    expect(LISTING_STATUS_LABELS.Expired).toBeTruthy()
  })
})

describe('RESERVATION_STATUS_LABELS', () => {
  it('has a non-empty label for every reservation status', () => {
    applyLanguage('ro')
    expect(RESERVATION_STATUS_LABELS.Active).toBeTruthy()
    expect(RESERVATION_STATUS_LABELS.Cancelled).toBeTruthy()
    expect(RESERVATION_STATUS_LABELS.Expired).toBeTruthy()
    expect(RESERVATION_STATUS_LABELS.Completed).toBeTruthy()
  })
})
