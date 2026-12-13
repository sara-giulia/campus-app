import { useEffect, useMemo } from 'react'
import L from 'leaflet'
import { MapContainer, Marker, Popup, TileLayer, useMap, useMapEvents } from 'react-leaflet'
import 'leaflet/dist/leaflet.css'
import './pickup-points.css'

// Leaflet's default markers load the icon URLs through Webpack's `require`, which does not
// work with Vite. Rebind the default icon to the images bundled with leaflet.
import markerIcon2x from 'leaflet/dist/images/marker-icon-2x.png'
import markerIcon from 'leaflet/dist/images/marker-icon.png'
import markerShadow from 'leaflet/dist/images/marker-shadow.png'

const iconDefault = L.icon({
  iconRetinaUrl: markerIcon2x,
  iconUrl: markerIcon,
  shadowUrl: markerShadow,
  iconSize: [25, 41],
  iconAnchor: [12, 41],
  popupAnchor: [1, -34],
  shadowSize: [41, 41],
})
L.Marker.prototype.options.icon = iconDefault

// A small blue dot with a white ring — the "you are here" marker. We use a divIcon rather than a
// pin so it reads as "current position" (Google Maps / Apple Maps use the same convention) and
// does not get confused with the pickup-point pin.
const iconMe = L.divIcon({
  className: 'pickup-map__me-marker',
  iconSize: [18, 18],
  iconAnchor: [9, 9],
  popupAnchor: [0, -9],
  html: '<span></span>',
})

// OpenStreetMap requires this exact attribution on every map that uses its tiles.
// The URL template is z/x/y, not z/y/x — with the axes swapped, the server returns tiles that look
// like pieces from different streets glued together, which reads as "tiles not loading in chunks".
const OSM_ATTRIBUTION = '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
const OSM_URL = 'https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png'

export interface MapMarker {
  id: string
  latitude: number
  longitude: number
  label: string
  description?: string
  // 'me' draws the blue "you are here" dot instead of the default pickup pin.
  variant?: 'pickup' | 'me'
}

interface PickupPointMapProps {
  markers: MapMarker[]
  // The center when the map first loads; defaults to the first marker, or Iași when there is none.
  center?: { latitude: number; longitude: number }
  zoom?: number
  // Called with the clicked position; omit to make the map read-only.
  onPick?: (coords: { latitude: number; longitude: number }) => void
  // When set, the map recenters on it. Use for "jump to the current pickup point" after a search
  // or a geolocation pick — never on every map click, which would animate the map on each pin
  // and fight the user trying to look around.
  focus?: { latitude: number; longitude: number } | null
  // Extra CSS class for the wrapper (lets a parent set the height).
  className?: string
  // When true, zoom out so every marker fits on screen. Use on a listing page once the user has
  // granted location — without this, the pickup point stays centered at street zoom and the
  // "you are here" dot is almost always off-screen, which reads as "distance shown but no me".
  fitAllMarkers?: boolean
}

// Street-level zoom: at 17 you see individual buildings and street names (like Google Maps when you
// drop a pin on an address). 14 was city-level and made a precise address useless.
const STREET_ZOOM = 17

export function PickupPointMap({ markers, center, zoom = STREET_ZOOM, onPick, focus, className, fitAllMarkers }: PickupPointMapProps) {
  const effectiveCenter = useMemo<[number, number]>(() => {
    if (center) return [center.latitude, center.longitude]
    const first = markers[0]
    if (first) return [first.latitude, first.longitude]
    return [47.1585, 27.6014]
  }, [center, markers])

  return (
    <div className={`pickup-map ${className ?? ''}`.trim()}>
      <MapContainer
        center={effectiveCenter}
        zoom={zoom}
        scrollWheelZoom
        style={{ height: '100%', width: '100%' }}
      >
        <TileLayer attribution={OSM_ATTRIBUTION} url={OSM_URL} maxZoom={19} />
        {markers.map((marker) => (
          <Marker
            key={marker.id}
            position={[marker.latitude, marker.longitude]}
            icon={marker.variant === 'me' ? iconMe : iconDefault}
          >
            <Popup>
              <strong>{marker.label}</strong>
              {marker.description && (
                <>
                  <br />
                  {marker.description}
                </>
              )}
            </Popup>
          </Marker>
        ))}
        {onPick && <ClickHandler onPick={onPick} />}
        {focus && <Recenter latitude={focus.latitude} longitude={focus.longitude} />}
        {fitAllMarkers && markers.length > 1 && <FitBounds markers={markers} />}
      </MapContainer>
    </div>
  )
}

// Zoom and pan so every marker fits in view. Runs once per marker-set change (e.g. the moment the
// "you are here" dot appears), not on every render — otherwise panning the map would snap it back.
function FitBounds({ markers }: { markers: MapMarker[] }) {
  const map = useMap()
  const signature = markers
    .map((m) => `${m.id}:${m.latitude.toFixed(5)},${m.longitude.toFixed(5)}`)
    .join('|')
  useEffect(() => {
    if (markers.length < 2) return
    const bounds = L.latLngBounds(markers.map((m) => [m.latitude, m.longitude] as [number, number]))
    map.fitBounds(bounds, { padding: [32, 32], maxZoom: STREET_ZOOM, animate: true })
    // signature changes whenever a marker's identity or position changes.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [map, signature])
  return null
}

function ClickHandler({ onPick }: { onPick: (coords: { latitude: number; longitude: number }) => void }) {
  useMapEvents({
    click: (event) => {
      onPick({ latitude: event.latlng.lat, longitude: event.latlng.lng })
    },
  })
  return null
}

function Recenter({ latitude, longitude }: { latitude: number; longitude: number }) {
  const map = useMap()
  useEffect(() => {
    // Keep the user's current zoom. Forcing street level back on every focus change undid their
    // "zoom out to look at the neighbourhood" the moment they picked a search result or geolocated,
    // which felt like the map was fighting them.
    map.setView([latitude, longitude], map.getZoom(), { animate: true })
  }, [map, latitude, longitude])
  return null
}
