import { useEffect, useRef, useState } from 'react'
import { reverseGeocode } from './nominatim'
import { DEFAULT_LAT, DEFAULT_LNG } from './types'
import type { CustomPickup } from '../listings/types'

export type PickupLocationMode = 'none' | 'official' | 'custom'

interface Params {
  pickupPointId: string | null
  customPickup: CustomPickup | null
  onChange: (next: { pickupPointId: string | null; customPickup: CustomPickup | null }) => void
}

// Owns the state of the seller's handoff-location chooser (which of the three modes is picked,
// the draft label and coordinates for the custom mode, and the focus the map should fly to on a
// search or geolocation pick but not on a plain map click). Also runs the reverse geocode when
// the seller moves the pin, aborting an in-flight call when the next click starts a new one.
export function usePickupLocation({ pickupPointId, customPickup, onChange }: Params) {
  const initialMode: PickupLocationMode = customPickup !== null ? 'custom' : pickupPointId !== null ? 'official' : 'none'
  const [mode, setMode] = useState<PickupLocationMode>(initialMode)
  const [labelDraft, setLabelDraft] = useState(customPickup?.label ?? '')
  const [latitude, setLatitude] = useState(customPickup?.latitude ?? DEFAULT_LAT)
  const [longitude, setLongitude] = useState(customPickup?.longitude ?? DEFAULT_LNG)
  // Only a search result or a "use my location" pick re-centers the map. A click on the map just
  // moves the pin — otherwise the map animated back after every tap and the user could not pan
  // or zoom to look for the right spot.
  const [focus, setFocus] = useState<{ latitude: number; longitude: number } | null>(
    customPickup ? { latitude: customPickup.latitude, longitude: customPickup.longitude } : null,
  )
  const reverseRef = useRef<AbortController | null>(null)

  useEffect(() => () => reverseRef.current?.abort(), [])

  function emitCustom(lat: number, lng: number, label: string): void {
    setLatitude(lat)
    setLongitude(lng)
    setLabelDraft(label)
    onChange({ pickupPointId: null, customPickup: { latitude: lat, longitude: lng, label } })
  }

  function switchMode(next: PickupLocationMode): void {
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

  return { mode, labelDraft, latitude, longitude, focus, switchMode, pickOnMap, changeLabel }
}
