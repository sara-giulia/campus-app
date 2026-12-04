import { useEffect, useId, useRef, useState, type ChangeEvent } from 'react'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'
import { MapPickerControls } from './MapPickerControls'
import { PickupPointMap } from './PickupPointMap'
import { usePickupPoints } from './pickupPoints'
import { kindLabel } from './labels'
import { reverseGeocode } from './nominatim'
import { DEFAULT_LAT, DEFAULT_LNG } from './types'
import type { CustomPickup } from '../listings/types'

type Mode = 'none' | 'official' | 'custom'

interface PickupLocationSectionProps {
  pickupPointId: string | null
  customPickup: CustomPickup | null
  onChange: (next: { pickupPointId: string | null; customPickup: CustomPickup | null }) => void
}

// The seller's handoff-location chooser: a radio group with three choices (no location, an
// admin-managed pickup point, or a free-form address). The custom option shows a warning, a map
// to click on, a search box, a "use my location" button, and an editable label that we pre-fill
// from a reverse geocode on each map click.
export function PickupLocationSection({ pickupPointId, customPickup, onChange }: PickupLocationSectionProps) {
  const t = useT()
  const { points, loaded } = usePickupPoints()
  const activePoints = points.filter((p) => p.isActive || p.id === pickupPointId)

  const initialMode: Mode = customPickup !== null ? 'custom' : pickupPointId !== null ? 'official' : 'none'
  const [mode, setMode] = useState<Mode>(initialMode)
  const [labelDraft, setLabelDraft] = useState(customPickup?.label ?? '')
  const [latitude, setLatitude] = useState(customPickup?.latitude ?? DEFAULT_LAT)
  const [longitude, setLongitude] = useState(customPickup?.longitude ?? DEFAULT_LNG)
  // Only a search result or a "use my location" pick re-centers the map. A click on the map just
  // moves the pin — otherwise the map animated back after every tap and the user could not pan
  // or zoom to look for the right spot.
  const [focus, setFocus] = useState<{ latitude: number; longitude: number } | null>(
    customPickup ? { latitude: customPickup.latitude, longitude: customPickup.longitude } : null,
  )

  const groupId = useId()
  const selectId = useId()
  const labelId = useId()
  const reverseRef = useRef<AbortController | null>(null)

  useEffect(() => () => reverseRef.current?.abort(), [])

  function emitCustom(lat: number, lng: number, label: string): void {
    setLatitude(lat)
    setLongitude(lng)
    setLabelDraft(label)
    onChange({ pickupPointId: null, customPickup: { latitude: lat, longitude: lng, label } })
  }

  function switchMode(next: Mode): void {
    setMode(next)
    if (next === 'none') {
      onChange({ pickupPointId: null, customPickup: null })
    } else if (next === 'official') {
      onChange({ pickupPointId, customPickup: null })
    } else {
      onChange({
        pickupPointId: null,
        customPickup: { latitude, longitude, label: labelDraft },
      })
    }
  }

  // `recenter` is true for a search pick or a geolocation jump (we want the map to fly to the new
  // point); it stays false for a plain map click so the map does not animate on top of the user.
  async function pickOnMap(
    coords: { latitude: number; longitude: number; label?: string },
    recenter: boolean,
  ): Promise<void> {
    if (recenter) setFocus({ latitude: coords.latitude, longitude: coords.longitude })
    if (coords.label) {
      emitCustom(coords.latitude, coords.longitude, coords.label)
      return
    }
    // Set the pin first so the UI reacts immediately, then enrich the label from the reverse geocode.
    emitCustom(coords.latitude, coords.longitude, labelDraft)
    reverseRef.current?.abort()
    const controller = new AbortController()
    reverseRef.current = controller
    try {
      const resolved = await reverseGeocode(coords.latitude, coords.longitude, controller.signal)
      if (!controller.signal.aborted && resolved) {
        emitCustom(coords.latitude, coords.longitude, resolved)
      }
    } catch {
      // A failed reverse geocode is not a blocker; the seller can type the label themselves.
    }
  }

  function changeLabel(next: string): void {
    setLabelDraft(next)
    onChange({
      pickupPointId: null,
      customPickup: { latitude, longitude, label: next },
    })
  }

  return (
    <div className="pickup-picker">
      <fieldset className="custom-pickup-toggle" role="radiogroup">
        <legend className="field__label">{t('pickupPoints.pickerLabel')}</legend>
        <label className="custom-pickup-toggle__option" htmlFor={`${groupId}-none`}>
          <input
            id={`${groupId}-none`}
            type="radio"
            name={groupId}
            checked={mode === 'none'}
            onChange={() => switchMode('none')}
          />
          <span>{t('customPickup.toggleNone')}</span>
        </label>
        <label className="custom-pickup-toggle__option" htmlFor={`${groupId}-official`}>
          <input
            id={`${groupId}-official`}
            type="radio"
            name={groupId}
            checked={mode === 'official'}
            onChange={() => switchMode('official')}
          />
          <span>{t('customPickup.toggleOfficial')}</span>
        </label>
        <label className="custom-pickup-toggle__option" htmlFor={`${groupId}-custom`}>
          <input
            id={`${groupId}-custom`}
            type="radio"
            name={groupId}
            checked={mode === 'custom'}
            onChange={() => switchMode('custom')}
          />
          <span>{t('customPickup.toggleCustom')}</span>
        </label>
      </fieldset>

      {mode === 'official' && (
        <>
          <label htmlFor={selectId}>{t('pickupPoints.pickerLabel')}</label>
          <select
            id={selectId}
            value={pickupPointId ?? ''}
            onChange={(event) =>
              onChange({
                pickupPointId: event.target.value === '' ? null : event.target.value,
                customPickup: null,
              })
            }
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
          {pickupPointId && (() => {
            const chosen = points.find((p) => p.id === pickupPointId) ?? null
            if (chosen === null) return null
            return (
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
            )
          })()}
        </>
      )}

      {mode === 'custom' && (
        <>
          <p className="custom-pickup-warning">{t('customPickup.warning')}</p>
          <p className="pickup-picker__hint">{t('customPickup.mapHint')}</p>
          <MapPickerControls onPick={(coords) => void pickOnMap(coords, true)} />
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
            onPick={(coords) => void pickOnMap(coords, false)}
          />
          <div className="field">
            <label className="field__label" htmlFor={labelId}>{t('customPickup.label')}</label>
            <input
              id={labelId}
              type="text"
              value={labelDraft}
              onChange={(e: ChangeEvent<HTMLInputElement>) => changeLabel(e.target.value)}
              placeholder={t('customPickup.labelPlaceholder')}
              maxLength={150}
            />
          </div>
        </>
      )}
    </div>
  )
}
