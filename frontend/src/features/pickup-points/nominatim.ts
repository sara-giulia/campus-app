// Nominatim (OpenStreetMap) search and reverse-geocoding client. Nominatim is free and does not
// need an API key; its usage policy limits callers to one request per second and asks for a stable
// User-Agent. The browser sets the User-Agent itself, so we can only control the request shape.
// We debounce in the component that calls `search` so that a user who is still typing does not
// blow through the limit.

const NOMINATIM_BASE = 'https://nominatim.openstreetmap.org'

export interface NominatimPlace {
  // place_id is unique per Nominatim release, good for React keys.
  id: string
  latitude: number
  longitude: number
  // A one-line human-readable address, Nominatim's `display_name`.
  label: string
}

interface NominatimSearchResult {
  place_id: number
  lat: string
  lon: string
  display_name: string
}

interface NominatimReverseResult {
  lat: string
  lon: string
  display_name: string
}

// Returns the top matches for a free-form query (city, street, place name). The caller passes an
// AbortSignal so a later keystroke cancels an in-flight request.
export async function searchPlaces(query: string, signal?: AbortSignal): Promise<NominatimPlace[]> {
  const trimmed = query.trim()
  if (trimmed.length < 2) return []

  const url = `${NOMINATIM_BASE}/search?format=json&limit=5&addressdetails=0&q=${encodeURIComponent(trimmed)}`
  const response = await fetch(url, { signal, headers: { Accept: 'application/json' } })
  if (!response.ok) throw new Error(`Nominatim search failed with ${response.status}`)
  const data = (await response.json()) as NominatimSearchResult[]
  return data.map((item) => ({
    id: String(item.place_id),
    latitude: Number(item.lat),
    longitude: Number(item.lon),
    label: item.display_name,
  }))
}

// Returns a human-readable label for a pair of coordinates, or null when Nominatim has nothing
// for that point (middle of a lake, say). The seller edits it afterwards.
export async function reverseGeocode(
  latitude: number,
  longitude: number,
  signal?: AbortSignal,
): Promise<string | null> {
  const url = `${NOMINATIM_BASE}/reverse?format=json&lat=${latitude}&lon=${longitude}&zoom=18&addressdetails=0`
  const response = await fetch(url, { signal, headers: { Accept: 'application/json' } })
  if (!response.ok) throw new Error(`Nominatim reverse failed with ${response.status}`)
  const data = (await response.json()) as NominatimReverseResult | { error?: string }
  if ('error' in data || !('display_name' in data)) return null
  return data.display_name
}
