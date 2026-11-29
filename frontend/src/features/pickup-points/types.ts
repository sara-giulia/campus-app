// Shapes shared by the pickup-points pages. They mirror the API DTOs in
// src/CampusMarket.Api/Features/PickupPoints and Domain/PickupPoints; the JSON
// converter on the API sends enums as text, so the strings here are exactly
// what the API returns.

export type PickupPointKind = 'Dorm' | 'Faculty' | 'Library' | 'Other'

export const PICKUP_POINT_KINDS: readonly PickupPointKind[] = [
  'Dorm',
  'Faculty',
  'Library',
  'Other',
] as const

export interface PickupPoint {
  id: string
  name: string
  kind: PickupPointKind
  latitude: number
  longitude: number
  isActive: boolean
}

export interface GetPickupPointsResponse {
  items: PickupPoint[]
  count: number
}

export interface CreatePickupPointRequest {
  name: string
  kind: PickupPointKind
  latitude: number
  longitude: number
  isActive: boolean
}

export interface CreatePickupPointResponse extends PickupPoint {}

export interface UpdatePickupPointRequest extends CreatePickupPointRequest {}

// A fixed default, used when a form first opens and no coordinates are set.
// Centred on Iași (the main campus); the admin can click anywhere on the map.
export const DEFAULT_LAT = 47.1585
export const DEFAULT_LNG = 27.6014
