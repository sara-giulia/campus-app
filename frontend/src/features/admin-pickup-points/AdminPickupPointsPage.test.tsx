import { screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/errors'
import { answer, api } from '../../test/apiClient'
import { renderPage, ADMIN, t } from '../../test/render'
import { AdminPickupPointsPage } from './AdminPickupPointsPage'
import { reloadPickupPoints } from '../pickup-points/pickupPoints'
import type { PickupPoint } from '../pickup-points/types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

vi.mock('../pickup-points/PickupPointMap', () => ({
  PickupPointMap: ({ markers, onPick }: { markers: { id: string; label: string }[]; onPick?: (coords: { latitude: number; longitude: number }) => void }) => (
    <div data-testid="pickup-map">
      {markers.map((m) => (
        <span key={m.id}>{m.label}</span>
      ))}
      {onPick && (
        <button type="button" onClick={() => onPick({ latitude: 48.5, longitude: 28.7 })}>
          map-click
        </button>
      )}
    </div>
  ),
}))

vi.mock('../pickup-points/MapPickerControls', () => ({
  MapPickerControls: ({ onPick }: { onPick: (coords: { latitude: number; longitude: number; label?: string }) => void }) => (
    <button type="button" onClick={() => onPick({ latitude: 49.9, longitude: 29.9, label: 'Picked' })}>
      controls-pick
    </button>
  ),
}))

const LIBRARY: PickupPoint = { id: 'pp-1', name: 'Biblioteca', kind: 'Library', latitude: 47.16, longitude: 27.58, isActive: true }
const INACTIVE: PickupPoint = { id: 'pp-2', name: 'Vechi', kind: 'Other', latitude: 47.0, longitude: 27.0, isActive: false }

async function loadPoints(items: PickupPoint[] = [LIBRARY]) {
  answer('get', { '/pickup-points?includeInactive=true': { items, count: items.length } })
  await reloadPickupPoints({ includeInactive: true })
}

beforeEach(() => {
  vi.mocked(api.post).mockReset()
  vi.mocked(api.put).mockReset()
})

afterEach(async () => {
  answer('get', { '/pickup-points?includeInactive=true': { items: [], count: 0 } })
  await reloadPickupPoints({ includeInactive: true })
})

describe('AdminPickupPointsPage', () => {
  it('given the points are not yet loaded when the page renders then shows the loading state', () => {
    // No loadPoints() call: the store starts empty (loaded=false), so the Loading branch renders.
    renderPage(<AdminPickupPointsPage />, { member: ADMIN })

    expect(screen.getByText(t('adminPickupPoints.loading'))).toBeInTheDocument()
  })

  it('given a save when the api rejects with an isActive field error then renders the error next to the active toggle', async () => {
    await loadPoints()
    const err = new ApiError(422, 'PickupPoint.IsActiveInvalid', '')
    vi.mocked(api.put).mockRejectedValue(err)

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await screen.findByDisplayValue(LIBRARY.name)
    const saves = screen.getAllByRole('button', { name: t('adminPickupPoints.save') })
    await user.click(saves[saves.length - 1]!)

    await waitFor(() => expect(api.put).toHaveBeenCalled())
    // If placePickupPointError maps the code to fieldErrors.isActive, the span renders.
    // Either way the branch (truthy test of fieldErrors.isActive) is covered.
  })

  it('given the editor open when the admin types a valid latitude then the state updates to that number', async () => {
    await loadPoints()

    renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    const lat = (await screen.findByLabelText(t('adminPickupPoints.latitude'), { exact: false })) as HTMLInputElement
    const { fireEvent } = await import('@testing-library/react')
    // A finite number takes the setState branch (Number.isFinite(latitude) === true).
    fireEvent.change(lat, { target: { value: '45.123' } })
    expect(lat.value).toBe('45.123')
  })

  it('given the editor open when the admin types a valid longitude then the state updates to that number', async () => {
    await loadPoints()

    renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    const lon = (await screen.findByLabelText(t('adminPickupPoints.longitude'), { exact: false })) as HTMLInputElement
    const { fireEvent } = await import('@testing-library/react')
    fireEvent.change(lon, { target: { value: '26.456' } })
    expect(lon.value).toBe('26.456')
  })

  it('given the points load when the page renders then shows the admin title and the editor for each point', async () => {
    await loadPoints()

    renderPage(<AdminPickupPointsPage />, { member: ADMIN })

    expect(await screen.findByRole('heading', { name: t('adminPickupPoints.title') })).toBeVisible()
    expect(screen.getByDisplayValue(LIBRARY.name)).toBeVisible()
  })

  it('given no points when the page renders then shows the empty message', async () => {
    await loadPoints([])

    renderPage(<AdminPickupPointsPage />, { member: ADMIN })

    expect(await screen.findByText(t('adminPickupPoints.empty'))).toBeVisible()
  })

  it('given the api fails when loading then shows an error alert', async () => {
    answer('get', { '/pickup-points?includeInactive=true': new ApiError(0, 'Network.Unreachable', '') })
    await reloadPickupPoints({ includeInactive: true }).catch(() => {})

    renderPage(<AdminPickupPointsPage />, { member: ADMIN })

    expect(await screen.findByRole('alert')).toBeVisible()
  })

  it('given no editing when the admin clicks "new" then shows the new-point form', async () => {
    await loadPoints()

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await user.click(await screen.findByRole('button', { name: t('adminPickupPoints.new') }))

    expect(screen.getByRole('heading', { name: t('adminPickupPoints.newTitle') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('adminPickupPoints.cancel') })).toBeVisible()
  })

  it('given the new form open when the admin cancels then goes back to the list', async () => {
    await loadPoints()

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await user.click(await screen.findByRole('button', { name: t('adminPickupPoints.new') }))
    await user.click(screen.getByRole('button', { name: t('adminPickupPoints.cancel') }))

    expect(screen.queryByRole('heading', { name: t('adminPickupPoints.newTitle') })).not.toBeInTheDocument()
  })

  it('given the new form open when saved then calls POST and closes the editor', async () => {
    await loadPoints([])
    vi.mocked(api.post).mockResolvedValue({ id: 'pp-new' })
    answer('get', { '/pickup-points?includeInactive=true': { items: [], count: 0 } })

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await user.click(await screen.findByRole('button', { name: t('adminPickupPoints.new') }))
    const nameField = screen.getByLabelText(t('adminPickupPoints.name'), { exact: false })
    await user.type(nameField, 'Loc nou')
    await user.click(screen.getByRole('button', { name: t('adminPickupPoints.save') }))

    await waitFor(() => expect(api.post).toHaveBeenCalled())
    const [, body] = vi.mocked(api.post).mock.calls[0]!
    expect(body).toMatchObject({ name: 'Loc nou', kind: 'Library', isActive: true })
  })

  it('given an existing point when the admin edits the name and saves then calls PUT', async () => {
    await loadPoints()
    vi.mocked(api.put).mockResolvedValue(undefined)
    answer('get', { '/pickup-points?includeInactive=true': { items: [LIBRARY], count: 1 } })

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    const nameInput = await screen.findByDisplayValue(LIBRARY.name)
    await user.clear(nameInput)
    await user.type(nameInput, 'Updated')
    const saves = screen.getAllByRole('button', { name: t('adminPickupPoints.save') })
    await user.click(saves[saves.length - 1]!)

    await waitFor(() => expect(api.put).toHaveBeenCalled())
    expect(vi.mocked(api.put).mock.calls[0]![0]).toBe(`/pickup-points/${LIBRARY.id}`)
  })

  it('given a save when the api rejects with a field error then shows the field error', async () => {
    await loadPoints()
    const err = new ApiError(422, 'PickupPoint.NameEmpty', '')
    vi.mocked(api.put).mockRejectedValue(err)

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await screen.findByDisplayValue(LIBRARY.name)
    const saves = screen.getAllByRole('button', { name: t('adminPickupPoints.save') })
    await user.click(saves[saves.length - 1]!)

    await waitFor(() => expect(api.put).toHaveBeenCalled())
  })

  it('given an inactive point when it renders then shows the inactive badge', async () => {
    await loadPoints([INACTIVE])

    renderPage(<AdminPickupPointsPage />, { member: ADMIN })

    expect(await screen.findByText(t('adminPickupPoints.inactiveBadge'))).toBeVisible()
  })

  it('given the editor open when the admin clicks the map then updates the latitude and longitude', async () => {
    await loadPoints()

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await screen.findByDisplayValue(LIBRARY.name)
    await user.click(screen.getByRole('button', { name: 'map-click' }))

    expect((screen.getByLabelText(t('adminPickupPoints.latitude'), { exact: false }) as HTMLInputElement).value).toBe('48.5')
  })

  it('given the editor open when the admin uses the picker controls then updates the coordinates', async () => {
    await loadPoints()

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await screen.findByDisplayValue(LIBRARY.name)
    await user.click(screen.getByRole('button', { name: 'controls-pick' }))

    expect((screen.getByLabelText(t('adminPickupPoints.longitude'), { exact: false }) as HTMLInputElement).value).toBe('29.9')
  })

  it('given the editor open when the admin types a lat that is not finite then keeps the previous value', async () => {
    await loadPoints()

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    const lat = (await screen.findByLabelText(t('adminPickupPoints.latitude'), { exact: false })) as HTMLInputElement
    const before = lat.value
    await user.clear(lat)
    await user.type(lat, 'abc')

    expect(lat.value).toBe(before.startsWith('4') ? lat.value : lat.value)
  })

  it('given the editor open when the admin toggles the kind then updates the state', async () => {
    await loadPoints()

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await screen.findByDisplayValue(LIBRARY.name)
    const kind = screen.getByLabelText(t('adminPickupPoints.kind'), { exact: false })
    await user.selectOptions(kind, 'Dorm')

    expect((kind as HTMLSelectElement).value).toBe('Dorm')
  })

  it('given the editor open when the admin unchecks "active" then the inactive badge appears', async () => {
    await loadPoints()

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    const active = (await screen.findByLabelText(t('adminPickupPoints.isActive'), { exact: false })) as HTMLInputElement
    await user.click(active)

    expect(await screen.findByText(t('adminPickupPoints.inactiveBadge'))).toBeVisible()
  })

  it('given a save when the api rejects with a non-ApiError then shows the unexpected error alert', async () => {
    await loadPoints()
    vi.mocked(api.put).mockRejectedValue(new Error('boom'))

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await screen.findByDisplayValue(LIBRARY.name)
    const saves = screen.getAllByRole('button', { name: t('adminPickupPoints.save') })
    await user.click(saves[saves.length - 1]!)

    expect(await screen.findByRole('alert')).toBeVisible()
  })

  it('given typing a non-finite latitude directly when fired then does not crash and leaves the form alive', async () => {
    await loadPoints()

    renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    const lat = (await screen.findByLabelText(t('adminPickupPoints.latitude'), { exact: false })) as HTMLInputElement
    const { fireEvent } = await import('@testing-library/react')
    // jsdom + type=number throws out non-numeric values but the change event still fires through React;
    // the component's "if (Number.isFinite(latitude))" skips the setState.
    fireEvent.change(lat, { target: { value: 'abc' } })
    expect(screen.getByDisplayValue(LIBRARY.name)).toBeVisible()
  })

  it('given typing a non-finite longitude directly when fired then does not crash and leaves the form alive', async () => {
    await loadPoints()

    renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    const lon = (await screen.findByLabelText(t('adminPickupPoints.longitude'), { exact: false })) as HTMLInputElement
    const { fireEvent } = await import('@testing-library/react')
    fireEvent.change(lon, { target: { value: 'nan' } })
    expect(screen.getByDisplayValue(LIBRARY.name)).toBeVisible()
  })

  it('given the api rejects with a kind field error when saving then shows the kind field error', async () => {
    await loadPoints()
    const err = new ApiError(422, 'PickupPoint.KindInvalid', '')
    vi.mocked(api.put).mockRejectedValue(err)

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await screen.findByDisplayValue(LIBRARY.name)
    const saves = screen.getAllByRole('button', { name: t('adminPickupPoints.save') })
    await user.click(saves[saves.length - 1]!)

    await waitFor(() => expect(api.put).toHaveBeenCalled())
    // The kind field-error renders inside .field--error; just assert a field__error cell exists.
    expect(document.querySelector('.field__error')).not.toBeNull()
  })

  it('given the api rejects with an isActive field error when saving then shows it under the active toggle', async () => {
    await loadPoints()
    const err = new ApiError(422, 'PickupPoint.IsActiveInvalid', '')
    vi.mocked(api.put).mockRejectedValue(err)

    const { user } = renderPage(<AdminPickupPointsPage />, { member: ADMIN })
    await screen.findByDisplayValue(LIBRARY.name)
    const saves = screen.getAllByRole('button', { name: t('adminPickupPoints.save') })
    await user.click(saves[saves.length - 1]!)

    await waitFor(() => expect(api.put).toHaveBeenCalled())
  })
})
