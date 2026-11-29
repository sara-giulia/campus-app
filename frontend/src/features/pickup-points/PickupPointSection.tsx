import { useState } from 'react'
import { translate } from '../../i18n/store'
import { useT } from '../../i18n/LanguageContext'
import { formatDistance, haversineKm, useGeolocation } from './distance'
import { kindLabel } from './labels'
import { PickupPointMap } from './PickupPointMap'
import { usePickupPoints } from './pickupPoints'

// The section shown on a listing's page: the pickup point's name and kind, the map, and a button
// that asks the browser for the current position so the distance can be shown. The coordinates
// never leave the page (the Haversine math runs in `distance.ts`); only the chosen pickup-point id
// came from the server.
export function PickupPointSection({ pickupPointId }: { pickupPointId: string | null }) {
  const t = useT()
  const { findById, loaded } = usePickupPoints()
  const [wantsDistance, setWantsDistance] = useState(false)
  const geo = useGeolocation(wantsDistance)

  if (!loaded || pickupPointId === null) return null
  const point = findById(pickupPointId)
  if (point === null) return null

  const distance =
    geo.status === 'ready' && geo.coords
      ? haversineKm(geo.coords, { latitude: point.latitude, longitude: point.longitude })
      : null

  return (
    <section className="listing-page__section">
      <h2 className="listing-page__section-title">{t('pickupPoints.listing.title')}</h2>
      <p>
        <strong>{point.name}</strong>{' '}
        <span className="pickup-kind-badge">{kindLabel(point.kind)}</span>
      </p>
      <PickupPointMap
        className="pickup-map--small"
        markers={[
          {
            id: point.id,
            latitude: point.latitude,
            longitude: point.longitude,
            label: point.name,
            description: translate(`pickupPoints.kind.${point.kind}` as const),
          },
        ]}
        center={{ latitude: point.latitude, longitude: point.longitude }}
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
