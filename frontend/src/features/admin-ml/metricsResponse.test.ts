import { describe, expect, it } from 'vitest'
import { parseMetrics } from './metricsResponse'

describe('parseMetrics', () => {
  it('given null when parsed then returns null', () => {
    expect(parseMetrics(null)).toBeNull()
  })

  it('given a non-object when parsed then returns null', () => {
    expect(parseMetrics('html')).toBeNull()
  })

  it('given no endpoints array when parsed then returns null', () => {
    expect(parseMetrics({ endpoints: 'not-an-array' })).toBeNull()
  })

  it('given empty endpoints and no ml predictions when parsed then returns empty lists', () => {
    expect(parseMetrics({ endpoints: [] })).toEqual({ endpoints: [], mlPredictions: [] })
  })

  it('given a well-shaped endpoint when parsed then keeps it', () => {
    const result = parseMetrics({
      endpoints: [{ route: 'GET /api/v1/listings', requests: 10, errors: 1, averageMs: 20, p95Ms: 40, statusCodes: { '200': 9, '500': 1 } }],
    })

    expect(result).toEqual({
      endpoints: [{ route: 'GET /api/v1/listings', requests: 10, errors: 1, averageMs: 20, p95Ms: 40, statusCodes: { '200': 9, '500': 1 } }],
      mlPredictions: [],
    })
  })

  it('given missing numbers when parsed then defaults them to 0 and null', () => {
    const result = parseMetrics({ endpoints: [{ route: 'r', requests: 'bad', errors: null, averageMs: 'x', p95Ms: null }] })

    expect(result?.endpoints[0]).toMatchObject({ route: 'r', requests: 0, errors: 0, averageMs: null, p95Ms: null, statusCodes: {} })
  })

  it('given a row without a route when parsed then drops it', () => {
    const result = parseMetrics({ endpoints: [{ requests: 10 }, { route: 'ok' }] })

    expect(result?.endpoints).toEqual([{ route: 'ok', requests: 0, errors: 0, averageMs: null, p95Ms: null, statusCodes: {} }])
  })

  it('given non-numeric status codes when parsed then drops them', () => {
    const result = parseMetrics({
      endpoints: [{ route: 'r', requests: 1, errors: 0, averageMs: 1, p95Ms: 2, statusCodes: { '200': 'bad', '500': 2 } }],
    })

    expect(result?.endpoints[0]!.statusCodes).toEqual({ '500': 2 })
  })

  it('given invalid status codes when parsed then returns an empty map', () => {
    const result = parseMetrics({ endpoints: [{ route: 'r', requests: 1, errors: 0, averageMs: null, p95Ms: null, statusCodes: 'not-object' }] })

    expect(result?.endpoints[0]!.statusCodes).toEqual({})
  })

  it('given mlPredictions when parsed then keeps the valid rows', () => {
    const result = parseMetrics({
      endpoints: [],
      mlPredictions: [{ model: 'Category', count: 100, averageMs: 5 }, { count: 10 }, 'not-an-object'],
    })

    expect(result?.mlPredictions).toEqual([{ model: 'Category', count: 100, averageMs: 5 }])
  })

  it('given ml predictions that is not an array when parsed then returns an empty list', () => {
    expect(parseMetrics({ endpoints: [], mlPredictions: 'not-an-array' })?.mlPredictions).toEqual([])
  })
})
