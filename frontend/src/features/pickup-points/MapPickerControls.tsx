import { useEffect, useRef, useState, type ChangeEvent, type KeyboardEvent } from 'react'
import { Button } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { searchPlaces, type NominatimPlace } from './nominatim'

// Controls that go above a PickupPointMap: a search box (city or address, powered by Nominatim)
// and a "Use my location" button. Both call `onPick` with the chosen coordinates; the parent then
// moves the map marker and, for the seller form, reverse-geocodes a label.
interface MapPickerControlsProps {
  onPick: (coords: { latitude: number; longitude: number; label?: string }) => void
}

export function MapPickerControls({ onPick }: MapPickerControlsProps) {
  const t = useT()
  const [query, setQuery] = useState('')
  const [results, setResults] = useState<NominatimPlace[]>([])
  const [searching, setSearching] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [locating, setLocating] = useState(false)
  const abortRef = useRef<AbortController | null>(null)

  useEffect(() => () => abortRef.current?.abort(), [])

  async function runSearch(): Promise<void> {
    const trimmed = query.trim()
    if (trimmed.length < 2) {
      setResults([])
      return
    }

    abortRef.current?.abort()
    const controller = new AbortController()
    abortRef.current = controller
    setSearching(true)
    setError(null)
    try {
      const places = await searchPlaces(trimmed, controller.signal)
      setResults(places)
      if (places.length === 0) setError(t('mapPicker.noResults'))
    } catch (err) {
      if (!(err instanceof DOMException && err.name === 'AbortError')) {
        setError(t('mapPicker.searchFailed'))
      }
    } finally {
      setSearching(false)
    }
  }

  function pickResult(place: NominatimPlace): void {
    onPick({ latitude: place.latitude, longitude: place.longitude, label: place.label })
    setResults([])
    setQuery(place.label)
  }

  function useMyLocation(): void {
    if (typeof navigator === 'undefined' || !navigator.geolocation) {
      setError(t('mapPicker.locationUnavailable'))
      return
    }
    setLocating(true)
    setError(null)
    navigator.geolocation.getCurrentPosition(
      (position) => {
        setLocating(false)
        onPick({ latitude: position.coords.latitude, longitude: position.coords.longitude })
      },
      (err) => {
        setLocating(false)
        setError(err.code === err.PERMISSION_DENIED ? t('mapPicker.locationDenied') : t('mapPicker.locationFailed'))
      },
      { enableHighAccuracy: false, maximumAge: 60_000, timeout: 10_000 },
    )
  }

  // The controls live inside the seller's listing form, so a nested <form> plus a type="submit"
  // button would flatten in HTML and submit the outer listing instead of running a map search.
  // The row is a <div> and Enter is caught on the input itself.
  function onInputKeyDown(event: KeyboardEvent<HTMLInputElement>): void {
    if (event.key === 'Enter') {
      event.preventDefault()
      void runSearch()
    }
  }

  return (
    <div className="map-picker-controls">
      <div className="map-picker-controls__row">
        <input
          className="map-picker-controls__input"
          type="search"
          value={query}
          placeholder={t('mapPicker.searchPlaceholder')}
          onChange={(e: ChangeEvent<HTMLInputElement>) => setQuery(e.target.value)}
          onKeyDown={onInputKeyDown}
        />
        <Button type="button" variant="ghost" loading={searching} onClick={() => void runSearch()}>
          {searching ? t('mapPicker.searching') : t('mapPicker.search')}
        </Button>
        <Button type="button" variant="ghost" onClick={useMyLocation} loading={locating}>
          {locating ? t('mapPicker.locating') : t('mapPicker.useMyLocation')}
        </Button>
      </div>
      {error && <p className="map-picker-controls__error">{error}</p>}
      {results.length > 0 && (
        <ul className="map-picker-controls__results">
          {results.map((place) => (
            <li key={place.id}>
              <button type="button" className="map-picker-controls__result" onClick={() => pickResult(place)}>
                {place.label}
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
