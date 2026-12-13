import { useId, type ChangeEvent } from 'react'
import { useT } from '../../i18n/LanguageContext'
import { MapPickerControls } from './MapPickerControls'
import { PickupPointMap } from './PickupPointMap'

interface Props {
  latitude: number
  longitude: number
  labelDraft: string
  focus: { latitude: number; longitude: number } | null
  onPick: (coords: { latitude: number; longitude: number; label?: string }, recenter: boolean) => void
  onLabelChange: (next: string) => void
}

// The free-form address editor: a warning, the search + "use my location" controls, the map
// (clickable to drop the pin) and the editable label field.
export function CustomPickupEditor({ latitude, longitude, labelDraft, focus, onPick, onLabelChange }: Props) {
  const t = useT()
  const labelId = useId()

  return (
    <>
      <p className="custom-pickup-warning">{t('customPickup.warning')}</p>
      <p className="pickup-picker__hint">{t('customPickup.mapHint')}</p>
      <MapPickerControls onPick={(coords) => onPick(coords, true)} />
      <PickupPointMap
        markers={[
          {
            id: 'custom',
            latitude,
            longitude,
            label: labelDraft || t('customPickup.toggleCustom'),
          },
        ]}
        center={{ latitude, longitude }}
        focus={focus}
        onPick={(coords) => onPick(coords, false)}
      />
      <div className="field">
        <label className="field__label" htmlFor={labelId}>
          {t('customPickup.label')}
        </label>
        <input
          id={labelId}
          type="text"
          value={labelDraft}
          onChange={(e: ChangeEvent<HTMLInputElement>) => onLabelChange(e.target.value)}
          placeholder={t('customPickup.labelPlaceholder')}
          maxLength={150}
        />
      </div>
    </>
  )
}
