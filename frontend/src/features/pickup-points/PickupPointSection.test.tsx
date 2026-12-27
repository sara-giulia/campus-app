import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import type { PickupPoint } from './types'

const usePickupPointsMock = vi.hoisted(() =>
  vi.fn<() => { points: PickupPoint[]; loaded: boolean; findById: (id: string | null | undefined) => PickupPoint | null }>(),
)
vi.mock('./pickupPoints', () => ({ usePickupPoints: usePickupPointsMock }))

vi.mock('./PickupPointMap', () => ({
  PickupPointMap: ({ markers }: { markers: { id: string; label: string }[] }) => (
    <div data-testid="pickup-map">
      {markers.map((m) => (
        <span key={m.id}>{m.label}</span>
      ))}
    </div>
  ),
}))

import { PickupPointSection } from './PickupPointSection'

const DORM: PickupPoint = { id: 'pp-1', name: 'Camin T17', kind: 'Dorm', latitude: 47.16, longitude: 27.61, isActive: true }

function setGeolocationGranted(latitude = 47.1, longitude = 27.5) {
  Object.defineProperty(globalThis.navigator, 'geolocation', {
    value: {
      getCurrentPosition: (success: PositionCallback) => success({ coords: { latitude, longitude } } as GeolocationPosition),
    },
    configurable: true,
  })
}

function setGeolocationDenied() {
  Object.defineProperty(globalThis.navigator, 'geolocation', {
    value: {
      getCurrentPosition: (_s: PositionCallback, fail: PositionErrorCallback) =>
        fail({ code: 1, message: '', PERMISSION_DENIED: 1, POSITION_UNAVAILABLE: 2, TIMEOUT: 3 } as GeolocationPositionError),
    },
    configurable: true,
  })
}

beforeEach(() => {
  usePickupPointsMock.mockReset()
  usePickupPointsMock.mockReturnValue({
    points: [DORM],
    loaded: true,
    findById: (id) => (id === DORM.id ? DORM : null),
  })
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('PickupPointSection', () => {
  it('given no pickup id and no custom pickup when rendered then renders nothing', () => {
    const { container } = renderPage(<PickupPointSection pickupPointId={null} />)
    expect(container).toBeEmptyDOMElement()
  })

  it('given a known pickup id when rendered then shows the name, kind badge and map', () => {
    renderPage(<PickupPointSection pickupPointId={DORM.id} />)

    const matches = screen.getAllByText(DORM.name)
    expect(matches.length).toBeGreaterThan(0)
    expect(screen.getByText(t('pickupPoints.kind.Dorm'))).toBeInTheDocument()
    expect(screen.getByTestId('pickup-map')).toHaveTextContent(DORM.name)
  })

  it('given an unknown id when rendered then renders nothing', () => {
    usePickupPointsMock.mockReturnValue({
      points: [DORM],
      loaded: true,
      findById: () => null,
    })
    const { container } = renderPage(<PickupPointSection pickupPointId="missing" />)
    expect(container).toBeEmptyDOMElement()
  })

  it('given points not loaded yet when rendered then renders nothing', () => {
    usePickupPointsMock.mockReturnValue({ points: [], loaded: false, findById: () => null })
    const { container } = renderPage(<PickupPointSection pickupPointId={DORM.id} />)
    expect(container).toBeEmptyDOMElement()
  })

  it('given a custom pickup when rendered then shows its label', () => {
    renderPage(<PickupPointSection pickupPointId={null} customPickup={{ latitude: 47.0, longitude: 27.0, label: 'Piata' }} />)

    expect(screen.getAllByText('Piata').length).toBeGreaterThan(0)
  })

  it('given the user clicks "show distance" when geolocation grants then shows the value and a "you are here" marker', async () => {
    setGeolocationGranted(DORM.latitude, DORM.longitude)

    const { user } = renderPage(<PickupPointSection pickupPointId={DORM.id} />)
    await user.click(screen.getByRole('button', { name: t('pickupPoints.distance.show') }))

    expect(await screen.findByText(t('pickupPoints.distance.youAreHere'))).toBeInTheDocument()
  })

  it('given the user clicks "show distance" when permission is denied then shows the denied message', async () => {
    setGeolocationDenied()

    const { user } = renderPage(<PickupPointSection pickupPointId={DORM.id} />)
    await user.click(screen.getByRole('button', { name: t('pickupPoints.distance.show') }))

    expect(await screen.findByText(t('pickupPoints.distance.denied'))).toBeInTheDocument()
  })

  it('given the user clicks "show distance" when position is unavailable then shows the unavailable message', async () => {
    Object.defineProperty(globalThis.navigator, 'geolocation', {
      value: {
        getCurrentPosition: (_s: PositionCallback, fail: PositionErrorCallback) =>
          fail({ code: 2, message: '', PERMISSION_DENIED: 1, POSITION_UNAVAILABLE: 2, TIMEOUT: 3 } as GeolocationPositionError),
      },
      configurable: true,
    })

    const { user } = renderPage(<PickupPointSection pickupPointId={DORM.id} />)
    await user.click(screen.getByRole('button', { name: t('pickupPoints.distance.show') }))

    expect(await screen.findByText(t('pickupPoints.distance.unavailable'))).toBeInTheDocument()
  })

  it('given geolocation is pending when the user asks for distance then the "checking" message is shown', async () => {
    // getCurrentPosition is called but never calls its success/fail callback, leaving geo.status === 'loading'.
    Object.defineProperty(globalThis.navigator, 'geolocation', {
      value: { getCurrentPosition: () => {} },
      configurable: true,
    })

    const { user } = renderPage(<PickupPointSection pickupPointId={DORM.id} />)
    await user.click(screen.getByRole('button', { name: t('pickupPoints.distance.show') }))

    expect(await screen.findByText(t('pickupPoints.distance.checking'))).toBeInTheDocument()
  })

  it('given no geolocation at all when the user asks for distance then the unavailable message is shown', async () => {
    // Removing the API entirely exercises the "error" (no geolocation) branch of the hook.
    Object.defineProperty(globalThis.navigator, 'geolocation', { value: undefined, configurable: true })

    const { user } = renderPage(<PickupPointSection pickupPointId={DORM.id} />)
    await user.click(screen.getByRole('button', { name: t('pickupPoints.distance.show') }))

    expect(await screen.findByText(t('pickupPoints.distance.unavailable'))).toBeInTheDocument()
  })
})
