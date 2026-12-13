import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { OfficialPickupPicker } from './OfficialPickupPicker'
import type { PickupPoint } from './types'

const usePickupPointsMock = vi.hoisted(() => vi.fn<() => { points: PickupPoint[]; loaded: boolean }>())
vi.mock('./pickupPoints', () => ({ usePickupPoints: usePickupPointsMock }))
vi.mock('./PickupPointMap', () => ({
  PickupPointMap: ({ markers, className }: { markers: { id: string; label: string }[]; className?: string }) => (
    <div data-testid="pickup-map" data-class={className}>
      {markers.map((m) => (
        <span key={m.id}>{m.label}</span>
      ))}
    </div>
  ),
}))

const DORM: PickupPoint = { id: 'pp-1', name: 'Camin T17', kind: 'Dorm', latitude: 47.16, longitude: 27.61, isActive: true }
const LIBRARY: PickupPoint = { id: 'pp-2', name: 'Biblioteca Centrala', kind: 'Library', latitude: 47.17, longitude: 27.58, isActive: true }
const INACTIVE: PickupPoint = { id: 'pp-3', name: 'Old place', kind: 'Other', latitude: 47.0, longitude: 27.0, isActive: false }

beforeEach(() => {
  usePickupPointsMock.mockReturnValue({ points: [DORM, LIBRARY], loaded: true })
})

describe('OfficialPickupPicker', () => {
  it('given active points when it renders then shows them in the dropdown and a hint', () => {
    renderPage(<OfficialPickupPicker pickupPointId={null} onPick={vi.fn()} />)

    expect(screen.getByRole('option', { name: `${t('pickupPoints.kind.Dorm')} · ${DORM.name}` })).toBeInTheDocument()
    expect(screen.getByRole('option', { name: `${t('pickupPoints.kind.Library')} · ${LIBRARY.name}` })).toBeInTheDocument()
    expect(screen.getByText(t('pickupPoints.pickerHint'))).toBeInTheDocument()
    expect(screen.queryByTestId('pickup-map')).not.toBeInTheDocument()
  })

  it('given no selection when the seller picks a point then reports its id', async () => {
    const onPick = vi.fn()

    const { user } = renderPage(<OfficialPickupPicker pickupPointId={null} onPick={onPick} />)
    await user.selectOptions(screen.getByRole('combobox'), DORM.id)

    expect(onPick).toHaveBeenCalledWith(DORM.id)
  })

  it('given a chosen point when the seller picks the empty option then reports null', async () => {
    const onPick = vi.fn()

    const { user } = renderPage(<OfficialPickupPicker pickupPointId={DORM.id} onPick={onPick} />)
    await user.selectOptions(screen.getByRole('combobox'), '')

    expect(onPick).toHaveBeenCalledWith(null)
  })

  it('given a chosen point when it renders then also shows the small map with its marker', () => {
    renderPage(<OfficialPickupPicker pickupPointId={DORM.id} onPick={vi.fn()} />)

    const map = screen.getByTestId('pickup-map')
    expect(map).toHaveAttribute('data-class', 'pickup-map--small')
    expect(map).toHaveTextContent(DORM.name)
  })

  it('given an inactive point that is the current selection when it renders then still lists it', () => {
    usePickupPointsMock.mockReturnValue({ points: [DORM, INACTIVE], loaded: true })

    renderPage(<OfficialPickupPicker pickupPointId={INACTIVE.id} onPick={vi.fn()} />)

    expect(screen.getByRole('option', { name: `${t('pickupPoints.kind.Other')} · ${INACTIVE.name}` })).toBeInTheDocument()
  })

  it('given the points have not loaded yet when it renders then disables the dropdown', () => {
    usePickupPointsMock.mockReturnValue({ points: [], loaded: false })

    renderPage(<OfficialPickupPicker pickupPointId={null} onPick={vi.fn()} />)

    expect(screen.getByRole('combobox')).toBeDisabled()
  })

  it('given the current pickup id is not among the points when it renders then skips the map', () => {
    renderPage(<OfficialPickupPicker pickupPointId="missing" onPick={vi.fn()} />)

    expect(screen.queryByTestId('pickup-map')).not.toBeInTheDocument()
  })
})
