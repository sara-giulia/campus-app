import { afterEach, describe, expect, it, vi } from 'vitest'
import { reverseGeocode, searchPlaces } from './nominatim'

function response(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('searchPlaces', () => {
  it('given a query shorter than two characters when called then returns an empty list without calling the API', async () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)

    expect(await searchPlaces('a')).toEqual([])
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('given a whitespace-only query when called then returns an empty list without calling the API', async () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)

    expect(await searchPlaces('  ')).toEqual([])
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('given a query when called then asks Nominatim for the top five results and maps them', async () => {
    const fetchMock = vi.fn().mockResolvedValue(
      response([
        { place_id: 1, lat: '46.77', lon: '23.6', display_name: 'Cluj-Napoca' },
        { place_id: 2, lat: '44.43', lon: '26.1', display_name: 'București' },
      ]),
    )
    vi.stubGlobal('fetch', fetchMock)

    const places = await searchPlaces('cluj')

    expect(places).toEqual([
      { id: '1', latitude: 46.77, longitude: 23.6, label: 'Cluj-Napoca' },
      { id: '2', latitude: 44.43, longitude: 26.1, label: 'București' },
    ])
    const [url, init] = fetchMock.mock.calls[0]!
    expect(url).toMatch(/\/search\?format=json&limit=5&addressdetails=0&q=cluj/)
    expect((init as RequestInit).headers).toMatchObject({ Accept: 'application/json' })
  })

  it('given an http error when called then throws with the status', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(response([], 503)))

    await expect(searchPlaces('cluj')).rejects.toThrow(/503/)
  })

  it('given an abort signal when the request is aborted then forwards the signal', async () => {
    const fetchMock = vi.fn().mockResolvedValue(response([]))
    vi.stubGlobal('fetch', fetchMock)
    const controller = new AbortController()

    await searchPlaces('cluj', controller.signal)

    expect((fetchMock.mock.calls[0]![1] as RequestInit).signal).toBe(controller.signal)
  })
})

describe('reverseGeocode', () => {
  it('given coordinates when called then asks Nominatim and returns its display name', async () => {
    const fetchMock = vi.fn().mockResolvedValue(response({ lat: '46', lon: '23', display_name: 'Piața Avram Iancu' }))
    vi.stubGlobal('fetch', fetchMock)

    expect(await reverseGeocode(46, 23)).toBe('Piața Avram Iancu')
    expect(fetchMock.mock.calls[0]![0]).toMatch(/\/reverse\?format=json&lat=46&lon=23&zoom=18&addressdetails=0/)
  })

  it('given Nominatim has no name for the point when called then returns null', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(response({ error: 'Unable to geocode' })))

    expect(await reverseGeocode(46, 23)).toBeNull()
  })

  it('given an http error when called then throws with the status', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(response({}, 500)))

    await expect(reverseGeocode(46, 23)).rejects.toThrow(/500/)
  })
})
