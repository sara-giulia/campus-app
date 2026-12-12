import { useId } from 'react'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'
import { kindLabel } from './labels'
import { PickupPointMap } from './PickupPointMap'
import { usePickupPoints } from './pickupPoints'

interface Props {
  pickupPointId: string | null
  onPick: (id: string | null) => void
}

// The dropdown for an admin-managed pickup point, plus a read-only map that shows the chosen
// one. Active points always show, and so does the already-selected point even if it is now
// inactive, so the seller never loses the value of an edit.
export function OfficialPickupPicker({ pickupPointId, onPick }: Props) {
  const t = useT()
  const selectId = useId()
  const { points, loaded } = usePickupPoints()
  const activePoints = points.filter((p) => p.isActive || p.id === pickupPointId)
  const chosen = pickupPointId ? (points.find((p) => p.id === pickupPointId) ?? null) : null

  return (
    <>
      <label htmlFor={selectId}>{t('pickupPoints.pickerLabel')}</label>
      <select
        id={selectId}
        value={pickupPointId ?? ''}
        onChange={(event) => onPick(event.target.value === '' ? null : event.target.value)}
        disabled={!loaded}
      >
        <option value="">{t('pickupPoints.none')}</option>
        {activePoints.map((point) => (
          <option key={point.id} value={point.id}>
            {kindLabel(point.kind)} · {point.name}
          </option>
        ))}
      </select>
      <p className="pickup-picker__hint">{t('pickupPoints.pickerHint')}</p>
      {chosen && (
        <PickupPointMap
          className="pickup-map--small"
          markers={[
            {
              id: chosen.id,
              latitude: chosen.latitude,
              longitude: chosen.longitude,
              label: chosen.name,
              description: translate(`pickupPoints.kind.${chosen.kind}` as const),
            },
          ]}
          center={{ latitude: chosen.latitude, longitude: chosen.longitude }}
          focus={{ latitude: chosen.latitude, longitude: chosen.longitude }}
        />
      )}
    </>
  )
}
