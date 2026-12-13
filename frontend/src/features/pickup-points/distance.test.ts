import { renderHook, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { formatDistance, haversineKm, useGeolocation, type Coords } from './distance'

const BUCHAREST: Coords = { latitude: 44.4268, longitude: 26.1025 }
const CLUJ: Coords = { latitude: 46.7712, longitude: 23.6236 }

describe('distance utils', () => {
  describe('haversineKm', () => {
    it('given the same point when measured then returns 0', () => {
      expect(haversineKm(BUCHAREST, BUCHAREST)).toBe(0)
    })

    it('given Bucharest and Cluj when measured then returns ~325 km', () => {
      const km = haversineKm(BUCHAREST, CLUJ)

      expect(km).toBeGreaterThan(300)
      expect(km).toBeLessThan(400)
    })
  })

  describe('formatDistance', () => {
    it.each([
      [0.3, '300 m'],
      [1, '1.0 km'],
      [1.25, '1.3 km'],
      [9.9, '9.9 km'],
      [15, '15 km'],
      [100, '100 km'],
    ])('given %f km when formatted then returns %s', (km, text) => {
      expect(formatDistance(km)).toBe(text)
    })

    it('given infinity when formatted then returns empty', () => {
      expect(formatDistance(Number.POSITIVE_INFINITY)).toBe('')
    })

    it('given a negative value when formatted then returns empty', () => {
      expect(formatDistance(-1)).toBe('')
    })
  })

  describe('useGeolocation', () => {
    const originalGeolocation = globalThis.navigator?.geolocation
    let mockGetCurrent: ReturnType<typeof vi.fn>

    beforeEach(() => {
      mockGetCurrent = vi.fn()
      Object.defineProperty(globalThis.navigator, 'geolocation', {
        configurable: true,
        value: { getCurrentPosition: mockGetCurrent },
      })
    })

    afterEach(() => {
      Object.defineProperty(globalThis.navigator, 'geolocation', {
        configurable: true,
        value: originalGeolocation,
      })
    })

    it('given enabled is false when the hook runs then it stays idle', () => {
      const { result } = renderHook(() => useGeolocation(false))

      expect(result.current.status).toBe('idle')
      expect(mockGetCurrent).not.toHaveBeenCalled()
    })

    it('given the geolocation resolves when the hook runs then stores the coords', async () => {
      mockGetCurrent.mockImplementation((success: (p: GeolocationPosition) => void) => {
        success({ coords: { latitude: 1, longitude: 2 } } as GeolocationPosition)
      })

      const { result } = renderHook(() => useGeolocation(true))

      await waitFor(() => expect(result.current.status).toBe('ready'))
      expect(result.current.coords).toEqual({ latitude: 1, longitude: 2 })
    })

    it('given permission is denied when the hook runs then the status is denied', async () => {
      mockGetCurrent.mockImplementation((_, error: (e: GeolocationPositionError) => void) => {
        error({ code: 1, PERMISSION_DENIED: 1, message: 'denied' } as GeolocationPositionError)
      })

      const { result } = renderHook(() => useGeolocation(true))

      await waitFor(() => expect(result.current.status).toBe('denied'))
    })

    it('given another error when the hook runs then the status is error', async () => {
      mockGetCurrent.mockImplementation((_, error: (e: GeolocationPositionError) => void) => {
        error({ code: 2, PERMISSION_DENIED: 1, message: 'timeout' } as GeolocationPositionError)
      })

      const { result } = renderHook(() => useGeolocation(true))

      await waitFor(() => expect(result.current.status).toBe('error'))
    })

    it('given no navigator.geolocation when the hook runs then returns unavailable', () => {
      Object.defineProperty(globalThis.navigator, 'geolocation', {
        configurable: true,
        value: undefined,
      })

      const { result } = renderHook(() => useGeolocation(true))

      expect(result.current.status).toBe('unavailable')
    })
  })
})
