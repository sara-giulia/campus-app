import { useEffect, useState } from 'react'

// Distances and the browser geolocation for the "closest" sort. The viewer's coordinates stay
// in the browser: they are never sent to the server, so the list is filtered client-side.

export interface Coords {
  latitude: number
  longitude: number
}

// Earth radius, mean value in km (the Haversine formula treats the Earth as a sphere).
const EARTH_RADIUS_KM = 6371

function toRadians(degrees: number): number {
  return (degrees * Math.PI) / 180
}

// The great-circle distance between two points in kilometres.
export function haversineKm(a: Coords, b: Coords): number {
  const dLat = toRadians(b.latitude - a.latitude)
  const dLng = toRadians(b.longitude - a.longitude)
  const sinDLat = Math.sin(dLat / 2)
  const sinDLng = Math.sin(dLng / 2)
  const h =
    sinDLat * sinDLat +
    Math.cos(toRadians(a.latitude)) * Math.cos(toRadians(b.latitude)) * sinDLng * sinDLng
  return 2 * EARTH_RADIUS_KM * Math.asin(Math.min(1, Math.sqrt(h)))
}

// "350 m" under 1 km, "1.2 km" otherwise.
export function formatDistance(km: number): string {
  if (!Number.isFinite(km) || km < 0) return ''
  if (km < 1) return `${Math.round(km * 1000)} m`
  return `${km.toFixed(km < 10 ? 1 : 0)} km`
}

export type GeolocationStatus = 'idle' | 'loading' | 'ready' | 'denied' | 'unavailable' | 'error'

export interface GeolocationState {
  status: GeolocationStatus
  coords: Coords | null
  error: string | null
}

// Asks the browser for the current position when `enabled` is true. `navigator.geolocation`
// shows the permission dialog on its own; a "denied" or "unavailable" status keeps the page
// usable without the distance info.
export function useGeolocation(enabled: boolean): GeolocationState {
  const [state, setState] = useState<GeolocationState>({ status: 'idle', coords: null, error: null })

  useEffect(() => {
    if (!enabled) {
      setState({ status: 'idle', coords: null, error: null })
      return
    }
    if (typeof navigator === 'undefined' || !navigator.geolocation) {
      setState({ status: 'unavailable', coords: null, error: null })
      return
    }

    setState({ status: 'loading', coords: null, error: null })
    const watcher = navigator.geolocation.getCurrentPosition(
      (position) => {
        setState({
          status: 'ready',
          coords: {
            latitude: position.coords.latitude,
            longitude: position.coords.longitude,
          },
          error: null,
        })
      },
      (error) => {
        setState({
          status: error.code === error.PERMISSION_DENIED ? 'denied' : 'error',
          coords: null,
          error: error.message,
        })
      },
      { enableHighAccuracy: false, maximumAge: 60_000, timeout: 10_000 },
    )
    // getCurrentPosition returns void; keep the reference check above for API shape only.
    void watcher
  }, [enabled])

  return state
}
