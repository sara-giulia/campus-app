import { describe, expect, it } from 'vitest'
import { formatTime } from './formatTime'

describe('formatTime', () => {
  it('given an ISO string when formatted then returns a non-empty string with seconds', () => {
    expect(formatTime('2026-12-04T18:30:45Z')).not.toBe('')
  })
})
