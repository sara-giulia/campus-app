import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ListingRowActions, type RowActions, type RowBusy } from './ListingRowActions'
import type { MyListingItem } from './myListings'

vi.mock('./ConfirmSaleButton', () => ({
  ConfirmSaleButton: ({ title }: { title: string }) => <button>{`confirm-${title}`}</button>,
}))

function listing(partial: Partial<MyListingItem> = {}): MyListingItem {
  return {
    id: 'l-1',
    sellerId: 's-1',
    title: 'T',
    category: 'Textbook',
    condition: 'Good',
    price: 10,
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

function busyAll(partial: Partial<RowBusy> = {}): RowBusy {
  return { publishing: false, promoting: false, renewing: false, deleting: false, ...partial }
}

function render(partial: Partial<MyListingItem> = {}, busy: Partial<RowBusy> = {}, statsOpen = false) {
  const actions: RowActions = {
    publish: vi.fn(),
    promote: vi.fn(),
    renew: vi.fn(),
    askDelete: vi.fn(),
    toggleStats: vi.fn(),
    reload: vi.fn(),
  }
  const r = renderPage(<ListingRowActions listing={listing(partial)} busy={busyAll(busy)} statsOpen={statsOpen} actions={actions} />)
  return { ...r, actions }
}

describe('ListingRowActions', () => {
  it('given a draft when rendered then shows publish, edit, delete and no stats', () => {
    render({ status: 'Draft' })

    expect(screen.getByRole('button', { name: t('myListings.publish') })).toBeVisible()
    expect(screen.getByRole('link', { name: t('myListings.edit') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('myListings.delete') })).toBeVisible()
    expect(screen.queryByRole('button', { name: t('myListings.stats') })).toBeNull()
  })

  it('given a draft when the publish button is clicked then calls publish', async () => {
    const { user, actions } = render({ status: 'Draft' })

    await user.click(screen.getByRole('button', { name: t('myListings.publish') }))

    expect(actions.publish).toHaveBeenCalledTimes(1)
  })

  it('given an active listing when the promote button is clicked then calls promote', async () => {
    const { user, actions } = render({ status: 'Active' })

    await user.click(screen.getByRole('button', { name: t('myListings.promote') }))

    expect(actions.promote).toHaveBeenCalledTimes(1)
  })

  it('given an active listing already promoted when rendered then no promote button is shown', () => {
    const future = new Date(Date.now() + 10 * 24 * 60 * 60 * 1000).toISOString()
    render({ status: 'Active', promotedUntil: future })

    expect(screen.queryByRole('button', { name: t('myListings.promote') })).toBeNull()
  })

  it('given a reserved listing when rendered then shows the confirm-sale button', () => {
    render({ status: 'Reserved', reservationId: 'r-1' })

    expect(screen.getByText('confirm-T')).toBeVisible()
  })

  it('given an expired listing when the renew button is clicked then calls renew', async () => {
    const { user, actions } = render({ status: 'Expired' })

    await user.click(screen.getByRole('button', { name: t('myListings.renew') }))

    expect(actions.renew).toHaveBeenCalledTimes(1)
  })

  it('given a sold listing when rendered then shows only the delete button', () => {
    render({ status: 'Sold' })

    expect(screen.queryByRole('button', { name: t('myListings.publish') })).toBeNull()
    expect(screen.queryByRole('button', { name: t('myListings.stats') })).toBeNull()
    expect(screen.queryByRole('link', { name: t('myListings.edit') })).toBeNull()
    expect(screen.getByRole('button', { name: t('myListings.delete') })).toBeVisible()
  })

  it('given a draft publishing when rendered then publish is busy and disabled', () => {
    render({ status: 'Draft' }, { publishing: true })

    expect(screen.getByRole('button', { name: t('myListings.publishing') })).toBeDisabled()
  })

  it('given delete is busy when rendered then it shows the deleting label', () => {
    render({ status: 'Active' }, { deleting: true })

    expect(screen.getByRole('button', { name: t('myListings.deleting') })).toBeDisabled()
  })

  it('given toggle stats is clicked when rendered then calls toggleStats with the listing id', async () => {
    const { user, actions } = render({ status: 'Active' })

    await user.click(screen.getByRole('button', { name: t('myListings.stats') }))

    expect(actions.toggleStats).toHaveBeenCalledWith('l-1')
  })

  it('given delete is clicked when rendered then calls askDelete', async () => {
    const { user, actions } = render({ status: 'Active' })

    await user.click(screen.getByRole('button', { name: t('myListings.delete') }))

    expect(actions.askDelete).toHaveBeenCalledTimes(1)
  })

  it('given a hidden listing when rendered then neither publish nor promote are shown', () => {
    render({ status: 'Hidden' })

    expect(screen.queryByRole('button', { name: t('myListings.publish') })).toBeNull()
    expect(screen.queryByRole('button', { name: t('myListings.promote') })).toBeNull()
  })
})
