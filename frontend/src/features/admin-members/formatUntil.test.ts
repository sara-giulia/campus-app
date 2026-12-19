import { describe, expect, it } from 'vitest'
import { formatUntil } from './formatUntil'

describe('formatUntil', () => {
  it('given an ISO string when formatted then returns a non-empty string', () => {
    expect(formatUntil('2026-12-04T18:30:00Z')).not.toBe('')
  })

  it('given a Date object when formatted then returns a non-empty string', () => {
    expect(formatUntil(new Date('2026-12-04T18:30:00Z'))).not.toBe('')
  })
})
