import { render } from '@testing-library/react'
import type { ReactNode } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

// react-leaflet relies on the real DOM/leaflet runtime; stub every component we use so we can
// inspect the props PickupPointMap feeds it. The children we render carry the props as
// data-attributes for easy assertions.
const fitBounds = vi.fn<(bounds: unknown, options: unknown) => void>()
const setView = vi.fn<(coords: [number, number], zoom: number, opts: unknown) => void>()
const getZoom = vi.fn<() => number>()
const useMapEventsHandlers: { click?: (event: { latlng: { lat: number; lng: number } }) => void } = {}

vi.mock('react-leaflet', () => {
  return {
    MapContainer: ({ children, center, zoom, style }: { children: ReactNode; center: [number, number]; zoom: number; style: unknown }) => (
      <div data-testid="map" data-center={center.join(',')} data-zoom={zoom} data-style={JSON.stringify(style)}>
        {children}
      </div>
    ),
    TileLayer: ({ attribution, url, maxZoom }: { attribution: string; url: string; maxZoom: number }) => (
      <div data-testid="tiles" data-url={url} data-attribution={attribution} data-max-zoom={maxZoom} />
    ),
    Marker: ({ position, icon, children }: { position: [number, number]; icon: { options?: { className?: string } }; children: ReactNode }) => (
      <div data-testid="marker" data-position={position.join(',')} data-variant={icon?.options?.className?.includes('me') ? 'me' : 'pickup'}>
        {children}
      </div>
    ),
    Popup: ({ children }: { children: ReactNode }) => <div data-testid="popup">{children}</div>,
    useMap: () => ({ fitBounds, setView, getZoom }),
    useMapEvents: (handlers: typeof useMapEventsHandlers) => {
      Object.assign(useMapEventsHandlers, handlers)
    },
  }
})

vi.mock('leaflet/dist/images/marker-icon-2x.png', () => ({ default: 'icon2x.png' }))
vi.mock('leaflet/dist/images/marker-icon.png', () => ({ default: 'icon.png' }))
vi.mock('leaflet/dist/images/marker-shadow.png', () => ({ default: 'shadow.png' }))

import { PickupPointMap, type MapMarker } from './PickupPointMap'

beforeEach(() => {
  getZoom.mockReturnValue(13)
})

afterEach(() => {
  fitBounds.mockClear()
  setView.mockClear()
  Object.keys(useMapEventsHandlers).forEach((k) => delete useMapEventsHandlers[k as keyof typeof useMapEventsHandlers])
})

describe('PickupPointMap', () => {
  it('given no markers and no center when rendered then centers on Iași by default', () => {
    const { getByTestId } = render(<PickupPointMap markers={[]} />)
    expect(getByTestId('map').getAttribute('data-center')).toBe('47.1585,27.6014')
  })

  it('given markers but no explicit center when rendered then centers on the first marker', () => {
    const markers: MapMarker[] = [{ id: 'a', latitude: 10, longitude: 20, label: 'A' }]
    const { getByTestId } = render(<PickupPointMap markers={markers} />)
    expect(getByTestId('map').getAttribute('data-center')).toBe('10,20')
  })

  it('given an explicit center when rendered then uses it over the markers', () => {
    const markers: MapMarker[] = [{ id: 'a', latitude: 10, longitude: 20, label: 'A' }]
    const { getByTestId } = render(<PickupPointMap markers={markers} center={{ latitude: 1, longitude: 2 }} />)
    expect(getByTestId('map').getAttribute('data-center')).toBe('1,2')
  })

  it('given a marker with a description when rendered then the popup shows both the label and the description', () => {
    const markers: MapMarker[] = [{ id: 'a', latitude: 10, longitude: 20, label: 'Cămin', description: 'Lângă intrare' }]
    const { getByText } = render(<PickupPointMap markers={markers} />)
    expect(getByText('Cămin')).toBeInTheDocument()
    expect(getByText('Lângă intrare')).toBeInTheDocument()
  })

  it('given a "me" marker when rendered then the marker uses the me icon variant', () => {
    const markers: MapMarker[] = [{ id: 'me', latitude: 10, longitude: 20, label: 'me', variant: 'me' }]
    const { getByTestId } = render(<PickupPointMap markers={markers} />)
    expect(getByTestId('marker').getAttribute('data-variant')).toBe('me')
  })

  it('given onPick is provided when the map is clicked then it is called with latitude and longitude', () => {
    const onPick = vi.fn()
    render(<PickupPointMap markers={[]} onPick={onPick} />)
    expect(useMapEventsHandlers.click).toBeDefined()
    useMapEventsHandlers.click!({ latlng: { lat: 1.23, lng: 4.56 } })
    expect(onPick).toHaveBeenCalledWith({ latitude: 1.23, longitude: 4.56 })
  })

  it('given a focus prop when rendered then setView is called with its coordinates and the current zoom', () => {
    render(<PickupPointMap markers={[]} focus={{ latitude: 5, longitude: 6 }} />)
    expect(setView).toHaveBeenCalledWith([5, 6], 13, { animate: true })
  })

  it('given fitAllMarkers true and more than one marker when rendered then fitBounds runs', () => {
    const markers: MapMarker[] = [
      { id: 'a', latitude: 1, longitude: 2, label: 'A' },
      { id: 'b', latitude: 3, longitude: 4, label: 'B' },
    ]
    render(<PickupPointMap markers={markers} fitAllMarkers />)
    expect(fitBounds).toHaveBeenCalled()
  })

  it('given fitAllMarkers true but only one marker when rendered then fitBounds does not run', () => {
    render(<PickupPointMap markers={[{ id: 'a', latitude: 1, longitude: 2, label: 'A' }]} fitAllMarkers />)
    expect(fitBounds).not.toHaveBeenCalled()
  })

  it('given a className when rendered then it is appended to pickup-map', () => {
    const { container } = render(<PickupPointMap markers={[]} className="tall" />)
    expect(container.querySelector('.pickup-map.tall')).not.toBeNull()
  })

  it('given no className when rendered then just pickup-map', () => {
    const { container } = render(<PickupPointMap markers={[]} />)
    const wrapper = container.querySelector('.pickup-map')!
    expect(wrapper.className).toBe('pickup-map')
  })
})
