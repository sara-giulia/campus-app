import { act, renderHook } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { usePickupLocation } from './usePickupLocation'
import { DEFAULT_LAT, DEFAULT_LNG } from './types'
import type { CustomPickup } from '../listings/types'

const reverseGeocodeMock = vi.hoisted(() => vi.fn<(lat: number, lng: number, signal?: AbortSignal) => Promise<string | null>>())
vi.mock('./nominatim', () => ({ reverseGeocode: reverseGeocodeMock }))

const CUSTOM: CustomPickup = { latitude: 47.1, longitude: 27.5, label: 'Piata Unirii' }

function setup(initial: { pickupPointId?: string | null; customPickup?: CustomPickup | null } = {}) {
  const onChange = vi.fn()
  const hook = renderHook(() =>
    usePickupLocation({
      pickupPointId: initial.pickupPointId ?? null,
      customPickup: initial.customPickup ?? null,
      onChange,
    }),
  )
  return { ...hook, onChange }
}

describe('usePickupLocation initial mode', () => {
  it('given a custom pickup when the hook mounts then starts in custom mode with its fields', () => {
    const { result } = setup({ customPickup: CUSTOM })

    expect(result.current.mode).toBe('custom')
    expect(result.current.labelDraft).toBe(CUSTOM.label)
    expect(result.current.latitude).toBe(CUSTOM.latitude)
    expect(result.current.longitude).toBe(CUSTOM.longitude)
    expect(result.current.focus).toEqual({ latitude: CUSTOM.latitude, longitude: CUSTOM.longitude })
  })

  it('given a pickup point id when the hook mounts then starts in official mode with empty custom fields', () => {
    const { result } = setup({ pickupPointId: 'pp-1' })

    expect(result.current.mode).toBe('official')
    expect(result.current.labelDraft).toBe('')
    expect(result.current.latitude).toBe(DEFAULT_LAT)
    expect(result.current.longitude).toBe(DEFAULT_LNG)
    expect(result.current.focus).toBeNull()
  })

  it('given nothing when the hook mounts then starts in none mode', () => {
    const { result } = setup()

    expect(result.current.mode).toBe('none')
  })
})

describe('usePickupLocation switchMode', () => {
  it('given custom mode when switching to none then clears both and reports it', () => {
    const { result, onChange } = setup({ customPickup: CUSTOM })

    act(() => result.current.switchMode('none'))

    expect(result.current.mode).toBe('none')
    expect(onChange).toHaveBeenLastCalledWith({ pickupPointId: null, customPickup: null })
  })

  it('given none mode when switching to official then keeps the current pickup id and clears custom', () => {
    const { result, onChange } = setup({ pickupPointId: 'pp-1' })

    act(() => result.current.switchMode('none'))
    act(() => result.current.switchMode('official'))

    expect(result.current.mode).toBe('official')
    expect(onChange).toHaveBeenLastCalledWith({ pickupPointId: 'pp-1', customPickup: null })
  })

  it('given none mode when switching to custom then emits the default custom pickup', () => {
    const { result, onChange } = setup()

    act(() => result.current.switchMode('custom'))

    expect(result.current.mode).toBe('custom')
    expect(onChange).toHaveBeenLastCalledWith({
      pickupPointId: null,
      customPickup: { latitude: DEFAULT_LAT, longitude: DEFAULT_LNG, label: '' },
    })
  })
})

describe('usePickupLocation changeLabel', () => {
  it('given a custom pickup when the label changes then emits the new label with the current coordinates', () => {
    const { result, onChange } = setup({ customPickup: CUSTOM })

    act(() => result.current.changeLabel('Piata Unirii nou'))

    expect(result.current.labelDraft).toBe('Piata Unirii nou')
    expect(onChange).toHaveBeenLastCalledWith({
      pickupPointId: null,
      customPickup: { latitude: CUSTOM.latitude, longitude: CUSTOM.longitude, label: 'Piata Unirii nou' },
    })
  })
})

describe('usePickupLocation pickOnMap', () => {
  it('given a pick with a label and recenter when called then emits the pair and moves focus', async () => {
    const { result, onChange } = setup({ customPickup: CUSTOM })

    await act(async () => {
      await result.current.pickOnMap({ latitude: 48.1, longitude: 28.2, label: 'Searched place' }, true)
    })

    expect(result.current.focus).toEqual({ latitude: 48.1, longitude: 28.2 })
    expect(result.current.labelDraft).toBe('Searched place')
    expect(onChange).toHaveBeenLastCalledWith({
      pickupPointId: null,
      customPickup: { latitude: 48.1, longitude: 28.2, label: 'Searched place' },
    })
    expect(reverseGeocodeMock).not.toHaveBeenCalled()
  })

  it('given a map click without a label when the reverse geocode succeeds then updates the label with it', async () => {
    reverseGeocodeMock.mockResolvedValueOnce('Strada Palat 1')
    const { result, onChange } = setup({ customPickup: CUSTOM })

    await act(async () => {
      await result.current.pickOnMap({ latitude: 48.0, longitude: 28.0 }, false)
    })

    expect(result.current.focus).toEqual({ latitude: CUSTOM.latitude, longitude: CUSTOM.longitude })
    expect(result.current.labelDraft).toBe('Strada Palat 1')
    expect(reverseGeocodeMock).toHaveBeenCalledWith(48.0, 28.0, expect.any(AbortSignal))
    expect(onChange).toHaveBeenLastCalledWith({
      pickupPointId: null,
      customPickup: { latitude: 48.0, longitude: 28.0, label: 'Strada Palat 1' },
    })
  })

  it('given the reverse geocode returns null when a map click runs then keeps the previous label draft', async () => {
    reverseGeocodeMock.mockResolvedValueOnce(null)
    const { result } = setup({ customPickup: CUSTOM })

    await act(async () => {
      await result.current.pickOnMap({ latitude: 48.0, longitude: 28.0 }, false)
    })

    expect(result.current.labelDraft).toBe(CUSTOM.label)
  })

  it('given the reverse geocode throws when a map click runs then swallows the error and keeps the pin', async () => {
    reverseGeocodeMock.mockRejectedValueOnce(new Error('offline'))
    const { result, onChange } = setup({ customPickup: CUSTOM })

    await act(async () => {
      await result.current.pickOnMap({ latitude: 48.0, longitude: 28.0 }, false)
    })

    expect(result.current.labelDraft).toBe(CUSTOM.label)
    expect(onChange).toHaveBeenLastCalledWith({
      pickupPointId: null,
      customPickup: { latitude: 48.0, longitude: 28.0, label: CUSTOM.label },
    })
  })

  it('given a second map click when the first reverse geocode is still pending then ignores the stale answer', async () => {
    let resolveFirst: ((value: string | null) => void) | undefined
    reverseGeocodeMock.mockImplementationOnce(
      () =>
        new Promise<string | null>((resolve) => {
          resolveFirst = resolve
        }),
    )
    reverseGeocodeMock.mockResolvedValueOnce('Second resolved')
    const { result } = setup({ customPickup: CUSTOM })

    let firstPromise: Promise<void> | undefined
    act(() => {
      firstPromise = result.current.pickOnMap({ latitude: 48.0, longitude: 28.0 }, false)
    })
    await act(async () => {
      await result.current.pickOnMap({ latitude: 49.0, longitude: 29.0 }, false)
    })
    await act(async () => {
      resolveFirst?.('First resolved')
      await firstPromise
    })

    expect(result.current.labelDraft).toBe('Second resolved')
  })
})

describe('usePickupLocation unmount', () => {
  it('given a pending reverse geocode when the component unmounts then aborts the controller', async () => {
    let signal: AbortSignal | undefined
    reverseGeocodeMock.mockImplementationOnce((_lat, _lng, s) => {
      signal = s
      return new Promise<string | null>(() => {})
    })
    const { result, unmount } = setup({ customPickup: CUSTOM })

    act(() => {
      void result.current.pickOnMap({ latitude: 48.0, longitude: 28.0 }, false)
    })
    unmount()

    expect(signal?.aborted).toBe(true)
  })
})
