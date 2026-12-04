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

// OpenStreetMap requires this exact attribution on every map that uses its tiles.
const OSM_ATTRIBUTION = '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
const OSM_URL = 'https://{s}.tile.openstreetmap.org/{z}/{y}/{x}.png'

export interface MapMarker {
  id: string
  latitude: number
  longitude: number
  label: string
  description?: string
}

interface PickupPointMapProps {
  markers: MapMarker[]
  // The center when the map first loads; defaults to the first marker, or Iași when there is none.
  center?: { latitude: number; longitude: number }
  zoom?: number
  // Called with the clicked position; omit to make the map read-only.
  onPick?: (coords: { latitude: number; longitude: number }) => void
  // When set, the map recenters on it. Use for "jump to the current pickup point".
  focus?: { latitude: number; longitude: number } | null
  // Extra CSS class for the wrapper (lets a parent set the height).
  className?: string
}

// Street-level zoom: at 17 you see individual buildings and street names (like Google Maps when you
// drop a pin on an address). 14 was city-level and made a precise address useless.
const STREET_ZOOM = 17

export function PickupPointMap({ markers, center, zoom = STREET_ZOOM, onPick, focus, className }: PickupPointMapProps) {
  const effectiveCenter = useMemo<[number, number]>(() => {
    if (center) return [center.latitude, center.longitude]
    if (markers.length > 0) return [markers[0].latitude, markers[0].longitude]
    return [47.1585, 27.6014]
  }, [center, markers])

  return (
    <div className={`pickup-map ${className ?? ''}`.trim()}>
      <MapContainer center={effectiveCenter} zoom={zoom} scrollWheelZoom={false} style={{ height: '100%', width: '100%' }}>
        <TileLayer attribution={OSM_ATTRIBUTION} url={OSM_URL} />
        {markers.map((marker) => (
          <Marker key={marker.id} position={[marker.latitude, marker.longitude]}>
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
      </MapContainer>
    </div>
  )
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
    // If the user has zoomed in further themselves, keep their zoom; otherwise go to street level
    // so a search result or a pin drop lands close enough to read the address.
    const nextZoom = Math.max(map.getZoom(), STREET_ZOOM)
    map.setView([latitude, longitude], nextZoom, { animate: true })
  }, [map, latitude, longitude])
  return null
}
