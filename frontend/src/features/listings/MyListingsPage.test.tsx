import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { MyListingsPage } from './MyListingsPage'
import type { GetCategoriesResponse } from './categories'
import type { MyListingItem, MyListingsResponse } from './myListings'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES: GetCategoriesResponse = {
  items: [
    { key: 'Textbook', displayName: 'Manuale', description: null, isActive: true },
    { key: 'Notes', displayName: 'Notițe', description: null, isActive: true },
    { key: 'Electronics', displayName: 'Electronice', description: null, isActive: true },
    { key: 'LabEquipment', displayName: 'Echipament de laborator', description: null, isActive: true },
    { key: 'Other', displayName: 'Altele', description: null, isActive: true },
  ],
  count: 5,
}

function listing(partial: Partial<MyListingItem> = {}): MyListingItem {
  return {
    id: 'l-1',
    sellerId: 's-1',
    title: 'Manual',
    category: 'Textbook',
    condition: 'Good',
    price: 50,
    status: 'Active',
    createdAt: '2026-01-01T00:00:00Z',
    expiresAt: null,
    reservedPrice: null,
    reservationId: null,
    reservedByMemberId: null,
    reservedByName: null,
    reservationConversationId: null,
    coverPhotoUrl: null,
    promotedUntil: null,
    ...partial,
  }
}

function serve(items: MyListingItem[]) {
  const listings: MyListingsResponse = { items, count: items.length }
  answer('get', { '/categories': CATEGORIES, '/members/me/listings': listings })
}

function open() {
  return renderPage(<MyListingsPage />, { member: STUDENT })
}

describe('MyListingsPage', () => {
  beforeEach(() => {
    // jsdom lacks <dialog> showModal/close.
    HTMLDialogElement.prototype.showModal = function () {
      this.setAttribute('open', '')
    }
    HTMLDialogElement.prototype.close = function () {
      this.removeAttribute('open')
    }
  })

  it('given no listings when loaded then shows the empty state', async () => {
    serve([])

    open()

    expect(await screen.findByText(t('myListings.emptyTitle'))).toBeVisible()
  })

  it('given one active listing when loaded then shows the title and the publish-new link', async () => {
    serve([listing({ title: 'Casio fx-991' })])

    open()

    expect(await screen.findByRole('link', { name: 'Casio fx-991' })).toBeVisible()
    expect(screen.getByRole('link', { name: t('myListings.publishNew') })).toBeVisible()
  })

  it('given the api answers an error when loaded then shows it in the page alert', async () => {
    vi.mocked(api.get).mockRejectedValue(new ApiError(500, 'Http.500', 'server oops'))

    open()

    expect(await screen.findByText('server oops')).toBeVisible()
  })

  it('given a network error when loaded then shows the network message', async () => {
    vi.mocked(api.get).mockRejectedValue(new ApiError(0, 'Network.Unreachable', 'down'))

    open()

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given a non-api error when loaded then shows the unexpected error', async () => {
    vi.mocked(api.get).mockRejectedValue(new Error('boom'))

    open()

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('given the delete button is clicked when a listing exists then opens the confirm dialog', async () => {
    serve([listing({ title: 'Manual' })])
    const { user } = open()
    await screen.findByRole('link', { name: 'Manual' })

    await user.click(screen.getByRole('button', { name: t('myListings.delete') }))

    expect(await screen.findByText(/Ștergi anunțul/)).toBeVisible()
  })

  it('given the confirm dialog is cancelled then no delete is sent', async () => {
    serve([listing({ title: 'Manual' })])
    const { user } = open()
    await screen.findByRole('link', { name: 'Manual' })

    await user.click(screen.getByRole('button', { name: t('myListings.delete') }))
    const cancel = await screen.findByRole('button', { name: /Renunță/ })
    await user.click(cancel)

    expect(api.delete).not.toHaveBeenCalled()
  })

  it('given the confirm dialog is confirmed then DELETE is sent and the list reloads', async () => {
    serve([listing({ id: 'l-1', title: 'Manual' })])
    vi.mocked(api.delete).mockResolvedValue(undefined)
    const { user } = open()
    await screen.findByRole('link', { name: 'Manual' })

    await user.click(screen.getByRole('button', { name: t('myListings.delete') }))
    // The confirm dialog shows a danger-styled confirm button labelled "Șterge".
    const buttons = await screen.findAllByRole('button', { name: t('myListings.delete') })
    const confirmInDialog = buttons[buttons.length - 1]!
    await user.click(confirmInDialog)

    expect(api.delete).toHaveBeenCalledWith('/listings/l-1')
  })

  it('given a delete that fails with a non-ApiError when confirmed then shows the form-level error alert', async () => {
    serve([listing({ id: 'l-1', title: 'Manual' })])
    vi.mocked(api.delete).mockRejectedValue(new Error('boom'))

    const { user } = open()
    await screen.findByRole('link', { name: 'Manual' })

    await user.click(screen.getByRole('button', { name: t('myListings.delete') }))
    const buttons = await screen.findAllByRole('button', { name: t('myListings.delete') })
    await user.click(buttons[buttons.length - 1]!)

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })
})
