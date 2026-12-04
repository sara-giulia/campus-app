import { useState } from 'react'
import { translate } from '../../i18n/store'
import { useT } from '../../i18n/LanguageContext'
import { formatDistance, haversineKm, useGeolocation } from './distance'
import { kindLabel } from './labels'
import { PickupPointMap, type MapMarker } from './PickupPointMap'
import { usePickupPoints } from './pickupPoints'
import type { PickupPoint } from './types'
import type { CustomPickup } from '../listings/types'

interface PickupPointSectionProps {
  pickupPointId: string | null
  customPickup?: CustomPickup | null
}

// The section shown on a listing's page: the pickup location's name, the map, and a button that
// asks the browser for the current position so the distance can be shown. One of two sources is
// used: an admin-managed pickup point (looked up by id from GET /pickup-points) or a seller-chosen
// custom address embedded in the listing. The coordinates never leave the page (Haversine runs in
// `distance.ts`); only the point id and the custom-address DTO came from the server.
export function PickupPointSection({ pickupPointId, customPickup }: PickupPointSectionProps) {
  const t = useT()
  const { findById, loaded } = usePickupPoints()
  const [wantsDistance, setWantsDistance] = useState(false)
  const geo = useGeolocation(wantsDistance)

  const target = resolveTarget(pickupPointId, customPickup, loaded, findById)
  if (target === null) return null

  const distance =
    geo.status === 'ready' && geo.coords
      ? haversineKm(geo.coords, { latitude: target.latitude, longitude: target.longitude })
      : null

  // Once the user has granted location access, also drop a "you are here" dot on the map, so the
  // distance number is anchored to a visible point and they can tell which way to head.
  const markers: MapMarker[] = [
    {
      id: target.id,
      latitude: target.latitude,
      longitude: target.longitude,
      label: target.name,
      description: target.description ?? undefined,
    },
  ]
  if (geo.status === 'ready' && geo.coords) {
    markers.push({
      id: 'me',
      latitude: geo.coords.latitude,
      longitude: geo.coords.longitude,
      label: t('pickupPoints.distance.youAreHere'),
      variant: 'me',
    })
  }

  return (
    <section className="listing-page__section">
      <h2 className="listing-page__section-title">{t('pickupPoints.listing.title')}</h2>
      <p>
        <strong>{target.name}</strong>
        {target.kindBadge && <> <span className="pickup-kind-badge">{target.kindBadge}</span></>}
      </p>
      <PickupPointMap
        className="pickup-map--small"
        markers={markers}
        center={{ latitude: target.latitude, longitude: target.longitude }}
        fitAllMarkers
      />
      <div className="pickup-distance">
        {geo.status === 'idle' && (
          <button
            type="button"
            className="pickup-distance__button"
            onClick={() => setWantsDistance(true)}
          >
            {t('pickupPoints.distance.show')}
          </button>
        )}
        {geo.status === 'loading' && <span>{t('pickupPoints.distance.checking')}</span>}
        {geo.status === 'ready' && distance !== null && (
          <span>{t('pickupPoints.distance.value', { distance: formatDistance(distance) })}</span>
        )}
        {geo.status === 'denied' && <span>{t('pickupPoints.distance.denied')}</span>}
        {(geo.status === 'unavailable' || geo.status === 'error') && (
          <span>{t('pickupPoints.distance.unavailable')}</span>
        )}
      </div>
    </section>
  )
}

interface Target {
  id: string
  latitude: number
  longitude: number
  name: string
  kindBadge: string | null
  description: string | null
}

function resolveTarget(
  pickupPointId: string | null,
  customPickup: CustomPickup | null | undefined,
  loaded: boolean,
  findById: (id: string | null | undefined) => PickupPoint | null,
): Target | null {
  if (customPickup) {
    return {
      id: 'custom',
      latitude: customPickup.latitude,
      longitude: customPickup.longitude,
      name: customPickup.label,
      kindBadge: null,
      description: null,
    }
  }
  if (pickupPointId === null || !loaded) return null
  const point = findById(pickupPointId)
  if (point === null) return null
  return {
    id: point.id,
    latitude: point.latitude,
    longitude: point.longitude,
    name: point.name,
    kindBadge: kindLabel(point.kind),
    description: translate(`pickupPoints.kind.${point.kind}` as const),
  }
}
