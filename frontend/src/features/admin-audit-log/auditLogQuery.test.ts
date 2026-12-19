import { describe, expect, it } from 'vitest'
import { buildQuery, localDayBound, NO_FILTERS, PAGE_SIZE, ROLE_TONES } from './auditLogQuery'

describe('auditLogQuery', () => {
  it('given PAGE_SIZE when read then is 20', () => {
    expect(PAGE_SIZE).toBe(20)
  })

  it('given NO_FILTERS when read then has empty values for every field', () => {
    expect(NO_FILTERS).toEqual({ action: '', targetType: '', from: '', to: '' })
  })

  it('given ROLE_TONES when read then maps each role to a tone', () => {
    expect(ROLE_TONES).toEqual({ Member: 'neutral', Admin: 'accent', System: 'warning' })
  })
})

describe('localDayBound', () => {
  it('given a day and the start of day when called then returns the ISO at local midnight', () => {
    const iso = localDayBound('2026-11-30', false)

    expect(new Date(iso).getDate()).toBe(30)
    expect(new Date(iso).getHours()).toBe(0)
  })

  it('given a day and the end of day when called then returns the ISO at the last millisecond', () => {
    const iso = localDayBound('2026-11-30', true)

    expect(new Date(iso).getHours()).toBe(23)
    expect(new Date(iso).getMinutes()).toBe(59)
    expect(new Date(iso).getMilliseconds()).toBe(999)
  })
})

describe('buildQuery', () => {
  it('given no filters when built then sends only page and pageSize', () => {
    expect(buildQuery(NO_FILTERS, 1)).toBe('page=1&pageSize=20')
  })

  it('given an action filter when built then adds it to the query', () => {
    expect(buildQuery({ ...NO_FILTERS, action: 'ListingHidden' }, 2)).toContain('action=ListingHidden')
  })

  it('given a targetType filter when built then adds it to the query', () => {
    expect(buildQuery({ ...NO_FILTERS, targetType: 'Listing' }, 1)).toContain('targetType=Listing')
  })

  it('given a from and to filter when built then adds them as ISO moments', () => {
    const query = buildQuery({ ...NO_FILTERS, from: '2026-11-30', to: '2026-12-01' }, 1)

    expect(query).toMatch(/from=/)
    expect(query).toMatch(/to=/)
  })
})
