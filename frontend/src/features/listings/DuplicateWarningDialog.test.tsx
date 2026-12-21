import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { DuplicateWarningDialog } from './DuplicateWarningDialog'
import type { DuplicateListingItem } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

beforeEach(() => {
  HTMLDialogElement.prototype.showModal = function () {
    this.open = true
  }
  HTMLDialogElement.prototype.close = function () {
    this.open = false
  }
})

function duplicate(overrides: Partial<DuplicateListingItem> = {}): DuplicateListingItem {
  return {
    id: 'l-1',
    title: 'Algebra liniară',
    status: 'Active',
    price: 25,
    createdAt: '2026-01-01T10:00:00Z',
    expiresAt: null,
    similarity: 0.85,
    ...overrides,
  }
}

describe('DuplicateWarningDialog', () => {
  it('given one duplicate when rendered then shows the singular lead', () => {
    renderPage(<DuplicateWarningDialog items={[duplicate()]} onDecide={vi.fn()} />)

    expect(screen.getByText(t('listings.duplicate.leadOne'))).toBeVisible()
  })

  it('given several duplicates when rendered then shows the plural lead with the count', () => {
    renderPage(<DuplicateWarningDialog items={[duplicate(), duplicate({ id: 'l-2' })]} onDecide={vi.fn()} />)

    expect(screen.getByText(t('listings.duplicate.leadMany', { count: 2 }))).toBeVisible()
  })

  it('given an expired duplicate when rendered then shows the renew hint and button', () => {
    renderPage(<DuplicateWarningDialog items={[duplicate({ status: 'Expired' })]} onDecide={vi.fn()} />)

    expect(screen.getByText(t('listings.duplicate.expiredHint'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('listings.duplicate.renew') })).toBeVisible()
  })

  it('when the user clicks publish anyway then onDecide is called with publish', async () => {
    const onDecide = vi.fn()
    const { user } = renderPage(<DuplicateWarningDialog items={[duplicate()]} onDecide={onDecide} />)

    await user.click(screen.getByRole('button', { name: t('listings.duplicate.publishAnyway') }))

    expect(onDecide).toHaveBeenCalledWith('publish')
  })

  it('when the user clicks cancel then onDecide is called with cancel', async () => {
    const onDecide = vi.fn()
    const { user } = renderPage(<DuplicateWarningDialog items={[duplicate()]} onDecide={onDecide} />)

    await user.click(screen.getByRole('button', { name: t('listings.duplicate.cancel') }))

    expect(onDecide).toHaveBeenCalledWith('cancel')
  })

  it('given an expired duplicate when the user renews it then calls the api and onDecide with renewed', async () => {
    answer('post', { '/listings/l-1/renew': undefined })
    const onDecide = vi.fn()
    const { user } = renderPage(<DuplicateWarningDialog items={[duplicate({ status: 'Expired' })]} onDecide={onDecide} />)

    await user.click(screen.getByRole('button', { name: t('listings.duplicate.renew') }))

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/renew')
    await vi.waitFor(() => expect(onDecide).toHaveBeenCalledWith('renewed'))
  })

  it('given the renew call fails when the user renews then shows the error alert', async () => {
    answer('post', { '/listings/l-1/renew': new ApiError(400, 'Listing.NotExpired', '') })
    const { user } = renderPage(<DuplicateWarningDialog items={[duplicate({ status: 'Expired' })]} onDecide={vi.fn()} />)

    await user.click(screen.getByRole('button', { name: t('listings.duplicate.renew') }))

    expect(await screen.findByText(t('listings.error.NotExpired'))).toBeVisible()
  })

  it('given the renew call fails with a non-api error when the user renews then shows the unexpected error', async () => {
    answer('post', { '/listings/l-1/renew': new Error('boom') })
    const { user } = renderPage(<DuplicateWarningDialog items={[duplicate({ status: 'Expired' })]} onDecide={vi.fn()} />)

    await user.click(screen.getByRole('button', { name: t('listings.duplicate.renew') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('given a reserved listing when rendered then shows the warning status badge', () => {
    renderPage(<DuplicateWarningDialog items={[duplicate({ status: 'Reserved' })]} onDecide={vi.fn()} />)

    expect(screen.getByText(/Rezervat|Reserved/i)).toBeVisible()
  })
})
