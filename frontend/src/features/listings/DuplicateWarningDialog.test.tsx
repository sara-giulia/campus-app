import { fireEvent, screen } from '@testing-library/react'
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

  it('given a draft duplicate when rendered then shows the neutral status badge', () => {
    renderPage(<DuplicateWarningDialog items={[duplicate({ status: 'Draft' })]} onDecide={vi.fn()} />)

    expect(screen.getByText(/Draft|Ciornă|Draft/i)).toBeVisible()
  })

  it('given Escape when pressed on the dialog then onDecide gets cancel', async () => {
    const onDecide = vi.fn()
    const { container } = renderPage(<DuplicateWarningDialog items={[duplicate()]} onDecide={onDecide} />)
    const dialog = container.querySelector('dialog')!
    fireEvent(dialog, new Event('cancel', { cancelable: true, bubbles: false }))
    expect(onDecide).toHaveBeenCalledWith('cancel')
  })

  it('given the renew call fails with an ApiError whose placeListingError returns a field-only error then falls back to err.message', async () => {
    answer('post', { '/listings/l-1/renew': new ApiError(422, 'Listing.TitleEmpty', 'something') })
    const { user } = renderPage(<DuplicateWarningDialog items={[duplicate({ status: 'Expired' })]} onDecide={vi.fn()} />)

    await user.click(screen.getByRole('button', { name: t('listings.duplicate.renew') }))

    expect(await screen.findByRole('alert')).toBeVisible()
  })

  it('given a renew is in flight when Escape is pressed then onDecide is NOT called with cancel', async () => {
    // A never-resolving renew keeps renewingId non-null, so onCancel's `if (renewingId === null)` falls through.
    answer('post', { '/listings/l-1/renew': new Promise(() => {}) })
    const onDecide = vi.fn()
    const { user, container } = renderPage(<DuplicateWarningDialog items={[duplicate({ status: 'Expired' })]} onDecide={onDecide} />)
    await user.click(screen.getByRole('button', { name: t('listings.duplicate.renew') }))

    const dialog = container.querySelector('dialog')!
    fireEvent(dialog, new Event('cancel', { cancelable: true, bubbles: false }))

    expect(onDecide).not.toHaveBeenCalledWith('cancel')
  })
})
