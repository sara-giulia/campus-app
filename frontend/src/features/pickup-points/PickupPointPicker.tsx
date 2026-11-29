import { useId } from 'react'
import { translate } from '../../i18n/store'
import { useT } from '../../i18n/LanguageContext'
import { PickupPointMap } from './PickupPointMap'
import { usePickupPoints } from './pickupPoints'
import { kindLabel } from './labels'

interface PickupPointPickerProps {
  value: string | null
  onChange: (id: string | null) => void
  label?: string
}

// A select with the active pickup points (grouped by kind) and a small map that recentres on
// the chosen one. `value` is the point id, or null for "no location".
export function PickupPointPicker({ value, onChange, label }: PickupPointPickerProps) {
  const t = useT()
  const selectId = useId()
  const { points, loaded } = usePickupPoints()

  const activePoints = points.filter((p) => p.isActive)
  const chosen = points.find((p) => p.id === value) ?? null

  return (
    <div className="pickup-picker">
      <label htmlFor={selectId}>{label ?? t('pickupPoints.pickerLabel')}</label>
      <select
        id={selectId}
        value={value ?? ''}
        onChange={(event) => onChange(event.target.value === '' ? null : event.target.value)}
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
    </div>
  )
}
