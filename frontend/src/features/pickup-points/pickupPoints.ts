import { useEffect, useSyncExternalStore } from 'react'
import { api } from '../../api/client'
import type {
  CreatePickupPointRequest,
  CreatePickupPointResponse,
  GetPickupPointsResponse,
  PickupPoint,
  UpdatePickupPointRequest,
} from './types'

// The pickup points from GET /api/v1/pickup-points, loaded once and shared by every page and
// form. An Admin changes them on /admin/pickup-points (?includeInactive=true for the Admin view).
//
// Usage: const { points, loaded, error } = usePickupPoints()
//   points.filter(p => p.isActive) → what the publish and edit forms offer and what the browse
//   filter shows.
// Until the first answer (or if it fails), the list is empty.

interface PickupPointsSnapshot {
  points: PickupPoint[]
  loaded: boolean
  error: unknown
  // true when the last request also asked for the inactive points (admin view);
  // reloadPickupPoints({ includeInactive: true }) sets it.
  includeInactive: boolean
}

let snapshot: PickupPointsSnapshot = {
  points: [],
  loaded: false,
  error: null,
  includeInactive: false,
}
let inFlight: Promise<void> | null = null
const listeners = new Set<() => void>()

function setSnapshot(next: PickupPointsSnapshot) {
  snapshot = next
  for (const listener of listeners) listener()
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

function getSnapshot(): PickupPointsSnapshot {
  return snapshot
}

async function fetchPickupPoints(includeInactive: boolean): Promise<void> {
  try {
    const path = includeInactive
      ? '/pickup-points?includeInactive=true'
      : '/pickup-points'
    const data = await api.get<GetPickupPointsResponse>(path, { auth: includeInactive })
    setSnapshot({ points: data.items, loaded: true, error: null, includeInactive })
  } catch (error) {
    setSnapshot({ ...snapshot, error })
  } finally {
    inFlight = null
  }
}

function startLoading(includeInactive: boolean, fresh: boolean): void {
  if (inFlight) return
  if (snapshot.loaded && !fresh && snapshot.includeInactive === includeInactive) return
  inFlight = fetchPickupPoints(includeInactive)
}

export async function reloadPickupPoints(
  { includeInactive = false }: { includeInactive?: boolean } = {},
): Promise<void> {
  if (inFlight) await inFlight
  inFlight = fetchPickupPoints(includeInactive)
  await inFlight
}

export function usePickupPoints(
  { fresh = false, includeInactive = false }: { fresh?: boolean; includeInactive?: boolean } = {},
) {
  const current = useSyncExternalStore(subscribe, getSnapshot)

  useEffect(() => {
    startLoading(includeInactive, fresh)
  }, [fresh, includeInactive])

  return {
    points: current.points,
    loaded: current.loaded,
    error: current.error,
    findById: (id: string | null | undefined): PickupPoint | null =>
      id === null || id === undefined ? null : (current.points.find((p) => p.id === id) ?? null),
  }
}

export async function createPickupPoint(request: CreatePickupPointRequest): Promise<CreatePickupPointResponse> {
  return api.post<CreatePickupPointResponse>('/pickup-points', request)
}

export async function updatePickupPoint(id: string, request: UpdatePickupPointRequest): Promise<void> {
  await api.put<void>(`/pickup-points/${id}`, request)
}
