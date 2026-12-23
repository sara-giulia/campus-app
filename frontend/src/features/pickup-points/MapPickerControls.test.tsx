import { screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { MapPickerControls } from './MapPickerControls'
import type { NominatimPlace } from './nominatim'

const searchPlacesMock = vi.hoisted(() => vi.fn<(query: string, signal?: AbortSignal) => Promise<NominatimPlace[]>>())
vi.mock('./nominatim', () => ({ searchPlaces: searchPlacesMock }))

const PLACE: NominatimPlace = { id: '1', latitude: 47.16, longitude: 27.58, label: 'Strada Universitatii, Iasi' }

beforeEach(() => {
  searchPlacesMock.mockReset()
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('MapPickerControls', () => {
  it('given a short query when the search button is clicked then does not call the API', async () => {
    searchPlacesMock.mockResolvedValue([PLACE])

    const { user } = renderPage(<MapPickerControls onPick={vi.fn()} />)
    await user.type(screen.getByRole('searchbox'), 'a')
    await user.click(screen.getByRole('button', { name: t('mapPicker.search') }))

    expect(searchPlacesMock).not.toHaveBeenCalled()
  })

  it('given a query with 2+ chars when searched then shows the result list', async () => {
    searchPlacesMock.mockResolvedValue([PLACE])

    const { user } = renderPage(<MapPickerControls onPick={vi.fn()} />)
    await user.type(screen.getByRole('searchbox'), 'Iasi')
    await user.click(screen.getByRole('button', { name: t('mapPicker.search') }))

    expect(await screen.findByRole('button', { name: PLACE.label })).toBeInTheDocument()
  })

  it('given no results when searched then shows an empty-results message', async () => {
    searchPlacesMock.mockResolvedValue([])

    const { user } = renderPage(<MapPickerControls onPick={vi.fn()} />)
    await user.type(screen.getByRole('searchbox'), 'xx')
    await user.click(screen.getByRole('button', { name: t('mapPicker.search') }))

    expect(await screen.findByText(t('mapPicker.noResults'))).toBeInTheDocument()
  })

  it('given a result when the user clicks it then reports the coords and label', async () => {
    searchPlacesMock.mockResolvedValue([PLACE])
    const onPick = vi.fn()

    const { user } = renderPage(<MapPickerControls onPick={onPick} />)
    await user.type(screen.getByRole('searchbox'), 'Iasi')
    await user.click(screen.getByRole('button', { name: t('mapPicker.search') }))

    const result = await screen.findByRole('button', { name: PLACE.label })
    await user.click(result)

    expect(onPick).toHaveBeenCalledWith({ latitude: PLACE.latitude, longitude: PLACE.longitude, label: PLACE.label })
  })

  it('given the api throws when searching then shows a search-failed message', async () => {
    searchPlacesMock.mockRejectedValue(new Error('boom'))

    const { user } = renderPage(<MapPickerControls onPick={vi.fn()} />)
    await user.type(screen.getByRole('searchbox'), 'Iasi')
    await user.click(screen.getByRole('button', { name: t('mapPicker.search') }))

    expect(await screen.findByText(t('mapPicker.searchFailed'))).toBeInTheDocument()
  })

  it('given an AbortError when searching then does not show a search-failed message', async () => {
    searchPlacesMock.mockRejectedValue(new DOMException('aborted', 'AbortError'))

    const { user } = renderPage(<MapPickerControls onPick={vi.fn()} />)
    await user.type(screen.getByRole('searchbox'), 'Iasi')
    await user.click(screen.getByRole('button', { name: t('mapPicker.search') }))

    await waitFor(() => expect(searchPlacesMock).toHaveBeenCalled())
    expect(screen.queryByText(t('mapPicker.searchFailed'))).not.toBeInTheDocument()
  })

  it('given the user presses Enter in the input then runs the search', async () => {
    searchPlacesMock.mockResolvedValue([PLACE])

    const { user } = renderPage(<MapPickerControls onPick={vi.fn()} />)
    await user.type(screen.getByRole('searchbox'), 'Iasi{Enter}')

    expect(await screen.findByRole('button', { name: PLACE.label })).toBeInTheDocument()
  })

  it('given the user uses location when geolocation is unavailable then shows the unavailable message', async () => {
    vi.stubGlobal('navigator', { ...globalThis.navigator, geolocation: undefined })

    const { user } = renderPage(<MapPickerControls onPick={vi.fn()} />)
    await user.click(screen.getByRole('button', { name: t('mapPicker.useMyLocation') }))

    expect(screen.getByText(t('mapPicker.locationUnavailable'))).toBeInTheDocument()
  })

  it('given the user allows location when granted then reports the coordinates', async () => {
    const getCurrentPosition = vi.fn((success: PositionCallback) => success({ coords: { latitude: 47.0, longitude: 27.0 } } as GeolocationPosition))
    vi.stubGlobal('navigator', { ...globalThis.navigator, geolocation: { getCurrentPosition } })
    const onPick = vi.fn()

    const { user } = renderPage(<MapPickerControls onPick={onPick} />)
    await user.click(screen.getByRole('button', { name: t('mapPicker.useMyLocation') }))

    expect(onPick).toHaveBeenCalledWith({ latitude: 47.0, longitude: 27.0 })
  })

  it('given the user denies permission when using location then shows the denied message', async () => {
    const getCurrentPosition = vi.fn((_success: PositionCallback, fail: PositionErrorCallback) =>
      fail({ code: 1, message: '', PERMISSION_DENIED: 1, POSITION_UNAVAILABLE: 2, TIMEOUT: 3 } as GeolocationPositionError),
    )
    vi.stubGlobal('navigator', { ...globalThis.navigator, geolocation: { getCurrentPosition } })

    const { user } = renderPage(<MapPickerControls onPick={vi.fn()} />)
    await user.click(screen.getByRole('button', { name: t('mapPicker.useMyLocation') }))

    expect(screen.getByText(t('mapPicker.locationDenied'))).toBeInTheDocument()
  })

  it('given another geolocation error when using location then shows the failed message', async () => {
    const getCurrentPosition = vi.fn((_success: PositionCallback, fail: PositionErrorCallback) =>
      fail({ code: 2, message: '', PERMISSION_DENIED: 1, POSITION_UNAVAILABLE: 2, TIMEOUT: 3 } as GeolocationPositionError),
    )
    vi.stubGlobal('navigator', { ...globalThis.navigator, geolocation: { getCurrentPosition } })

    const { user } = renderPage(<MapPickerControls onPick={vi.fn()} />)
    await user.click(screen.getByRole('button', { name: t('mapPicker.useMyLocation') }))

    expect(screen.getByText(t('mapPicker.locationFailed'))).toBeInTheDocument()
  })

  it('given geolocation never answers when the user asks then the button shows the locating label', async () => {
    // Never-resolving getCurrentPosition keeps `locating` true, exposing the locating-label branch.
    const getCurrentPosition = vi.fn(() => undefined)
    vi.stubGlobal('navigator', { ...globalThis.navigator, geolocation: { getCurrentPosition } })

    const { user } = renderPage(<MapPickerControls onPick={vi.fn()} />)
    await user.click(screen.getByRole('button', { name: t('mapPicker.useMyLocation') }))

    expect(await screen.findByRole('button', { name: t('mapPicker.locating') })).toBeVisible()
  })
})
