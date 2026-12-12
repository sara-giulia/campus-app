import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { CustomPickupEditor } from './CustomPickupEditor'

const pickupMapOnPick = vi.hoisted(() => vi.fn())
const controlsOnPick = vi.hoisted(() => vi.fn())

vi.mock('./PickupPointMap', () => ({
  PickupPointMap: ({
    markers,
    onPick,
  }: {
    markers: { id: string; label: string }[]
    onPick?: (coords: { latitude: number; longitude: number }) => void
  }) => {
    if (onPick) pickupMapOnPick.mockImplementation(onPick)
    return (
      <div data-testid="pickup-map">
        {markers.map((m) => <span key={m.id}>{m.label}</span>)}
        <button type="button" onClick={() => onPick?.({ latitude: 48.5, longitude: 28.7 })}>
          map-click
        </button>
      </div>
    )
  },
}))
vi.mock('./MapPickerControls', () => ({
  MapPickerControls: ({
    onPick,
  }: {
    onPick: (coords: { latitude: number; longitude: number; label?: string }) => void
  }) => {
    controlsOnPick.mockImplementation(onPick)
    return (
      <button type="button" onClick={() => onPick({ latitude: 49.9, longitude: 29.9, label: 'Searched' })}>
        controls-pick
      </button>
    )
  },
}))

const BASE = { latitude: 47.1, longitude: 27.5, labelDraft: 'Piata Unirii', focus: null }

describe('CustomPickupEditor', () => {
  it('given a filled draft when it renders then shows the warning, hint, map marker with the label and the input', () => {
    renderPage(<CustomPickupEditor {...BASE} onPick={vi.fn()} onLabelChange={vi.fn()} />)

    expect(screen.getByText(t('customPickup.warning'))).toBeInTheDocument()
    expect(screen.getByText(t('customPickup.mapHint'))).toBeInTheDocument()
    expect(screen.getByTestId('pickup-map')).toHaveTextContent(BASE.labelDraft)
    expect(screen.getByRole('textbox', { name: t('customPickup.label') })).toHaveValue(BASE.labelDraft)
  })

  it('given an empty draft when it renders then uses the custom-toggle label as the map marker name', () => {
    renderPage(<CustomPickupEditor {...BASE} labelDraft="" onPick={vi.fn()} onLabelChange={vi.fn()} />)

    expect(screen.getByTestId('pickup-map')).toHaveTextContent(t('customPickup.toggleCustom'))
  })

  it('given the editor is open when the seller clicks on the map then reports it without recentering', async () => {
    const onPick = vi.fn()
    const { user } = renderPage(<CustomPickupEditor {...BASE} onPick={onPick} onLabelChange={vi.fn()} />)

    await user.click(screen.getByText('map-click'))

    expect(onPick).toHaveBeenCalledWith({ latitude: 48.5, longitude: 28.7 }, false)
  })

  it('given the editor is open when the seller picks from the controls then reports it with recenter', async () => {
    const onPick = vi.fn()
    const { user } = renderPage(<CustomPickupEditor {...BASE} onPick={onPick} onLabelChange={vi.fn()} />)

    await user.click(screen.getByText('controls-pick'))

    expect(onPick).toHaveBeenCalledWith({ latitude: 49.9, longitude: 29.9, label: 'Searched' }, true)
  })

  it('given the editor is open when the seller types a new label then reports every edit', async () => {
    const onLabelChange = vi.fn()
    const { user } = renderPage(<CustomPickupEditor {...BASE} labelDraft="" onPick={vi.fn()} onLabelChange={onLabelChange} />)

    await user.type(screen.getByRole('textbox', { name: t('customPickup.label') }), 'ab')

    expect(onLabelChange).toHaveBeenNthCalledWith(1, 'a')
    expect(onLabelChange).toHaveBeenNthCalledWith(2, 'b')
  })
})
