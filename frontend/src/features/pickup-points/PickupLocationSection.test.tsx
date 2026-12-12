import { screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { PickupLocationSection } from './PickupLocationSection'
import { reloadPickupPoints } from './pickupPoints'
import type { PickupPoint } from './types'
import type { CustomPickup } from '../listings/types'

vi.mock('../../api/client', () => import('../../test/apiClient'))
vi.mock('./PickupPointMap', () => ({
  PickupPointMap: ({
    markers,
    onPick,
  }: {
    markers: { id: string; label: string }[]
    onPick?: (coords: { latitude: number; longitude: number }) => void
  }) => (
    <div data-testid="pickup-map">
      {markers.map((m) => <span key={m.id}>{m.label}</span>)}
      {onPick && <button type="button" onClick={() => onPick({ latitude: 48.5, longitude: 28.7 })}>map-click</button>}
    </div>
  ),
}))
vi.mock('./MapPickerControls', () => ({
  MapPickerControls: ({
    onPick,
  }: {
    onPick: (coords: { latitude: number; longitude: number; label?: string }) => void
  }) => (
    <button type="button" onClick={() => onPick({ latitude: 49.9, longitude: 29.9, label: 'Picked' })}>
      controls-pick
    </button>
  ),
}))
vi.mock('./nominatim', () => ({ reverseGeocode: vi.fn().mockResolvedValue(null) }))

const DORM: PickupPoint = { id: 'pp-1', name: 'Camin T17', kind: 'Dorm', latitude: 47.16, longitude: 27.61, isActive: true }
const CUSTOM: CustomPickup = { latitude: 47.1, longitude: 27.5, label: 'Piata Unirii' }

async function loadPoints(items: PickupPoint[] = [DORM]) {
  answer('get', { '/pickup-points': { items, count: items.length } })
  await reloadPickupPoints()
}

afterEach(async () => {
  answer('get', { '/pickup-points': { items: [], count: 0 } })
  await reloadPickupPoints()
})

describe('PickupLocationSection initial render', () => {
  it('given no location when it renders then only shows the mode toggle', async () => {
    await loadPoints()

    renderPage(<PickupLocationSection pickupPointId={null} customPickup={null} onChange={vi.fn()} />)

    expect(screen.getByRole('radio', { name: t('customPickup.toggleNone') })).toBeChecked()
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()
    expect(screen.queryByTestId('pickup-map')).not.toBeInTheDocument()
  })

  it('given a pickup id when it renders then starts in official mode and shows the dropdown', async () => {
    await loadPoints()

    renderPage(<PickupLocationSection pickupPointId={DORM.id} customPickup={null} onChange={vi.fn()} />)

    expect(screen.getByRole('radio', { name: t('customPickup.toggleOfficial') })).toBeChecked()
    expect(screen.getByRole('combobox')).toHaveValue(DORM.id)
  })

  it('given a custom pickup when it renders then starts in custom mode and shows its label', async () => {
    await loadPoints()

    renderPage(<PickupLocationSection pickupPointId={null} customPickup={CUSTOM} onChange={vi.fn()} />)

    expect(screen.getByRole('radio', { name: t('customPickup.toggleCustom') })).toBeChecked()
    expect(screen.getByRole('textbox', { name: t('customPickup.label') })).toHaveValue(CUSTOM.label)
  })
})

describe('PickupLocationSection interactions', () => {
  it('given official mode when the seller picks a point from the dropdown then reports the pair without a custom pickup', async () => {
    await loadPoints()
    const onChange = vi.fn()

    const { user } = renderPage(
      <PickupLocationSection pickupPointId={null} customPickup={null} onChange={onChange} />,
    )
    await user.click(screen.getByRole('radio', { name: t('customPickup.toggleOfficial') }))
    await user.selectOptions(screen.getByRole('combobox'), DORM.id)

    expect(onChange).toHaveBeenLastCalledWith({ pickupPointId: DORM.id, customPickup: null })
  })

  it('given custom mode when the seller picks from the map controls then reports the pair without a pickup id', async () => {
    await loadPoints()
    const onChange = vi.fn()

    const { user } = renderPage(
      <PickupLocationSection pickupPointId={null} customPickup={CUSTOM} onChange={onChange} />,
    )
    await user.click(screen.getByText('controls-pick'))

    expect(onChange).toHaveBeenLastCalledWith({
      pickupPointId: null,
      customPickup: { latitude: 49.9, longitude: 29.9, label: 'Picked' },
    })
  })
})
