import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { EditListingPage } from './EditListingPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES = {
  items: [{ key: 'Textbook', displayName: 'Manuale', description: null, isActive: true }],
  count: 1,
}

function listing(overrides: Record<string, unknown> = {}) {
  return {
    id: 'l-1',
    title: 'Algebra',
    description: 'desc',
    category: 'Textbook',
    condition: 'Good',
    price: 25,
    status: 'Active',
    pickupPointId: null,
    customPickup: null,
    sellerId: 'u-1',
    sellerName: 'Ana',
    publishedAt: '2026-01-01T10:00:00Z',
    ...overrides,
  }
}

function open(route = '/my/listings/l-1/edit') {
  return renderPage(<EditListingPage />, {
    route,
    path: '/my/listings/:id/edit',
    member: STUDENT,
  })
}

describe('EditListingPage', () => {
  it('when the page opens then shows the loading state', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': listing(),
    })

    open()

    expect(await screen.findByRole('heading', { name: t('listings.edit.title') })).toBeVisible()
  })

  it('given a loaded listing when the page opens then shows the form filled in', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': listing(),
    })

    open()

    expect(await screen.findByDisplayValue('Algebra')).toBeVisible()
  })

  it('given a not found listing when the page opens then shows the error alert', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': new ApiError(404, 'Listing.NotFound', ''),
    })

    open()

    expect(await screen.findByText(t('listings.error.NotFound'))).toBeVisible()
    expect(screen.getByRole('link', { name: t('listings.edit.back') })).toHaveAttribute('href', '/my/listings')
  })

  it('given a network error when the page opens then shows the fallback error', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [], count: 0 },
      '/listings/l-1': new ApiError(0, 'Network.Unreachable', ''),
    })

    open()

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })
})
