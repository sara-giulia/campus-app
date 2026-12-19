import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT } from '../../test/render'
import { SellerProfilePage } from './SellerProfilePage'
import type { PublicProfile } from '../listings/publicTypes'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES = { items: [], count: 0 }

function profile(overrides: Partial<PublicProfile> = {}): PublicProfile {
  return {
    id: 'm-1',
    name: 'Ana',
    memberSince: '2026-01-01T10:00:00Z',
    averageRating: 4.5,
    reviewCount: 3,
    activeListings: [],
    avatarUrl: null,
    ...overrides,
  }
}

function reviews(items: Array<Record<string, unknown>> = [], total = 0) {
  return { memberId: 'm-1', averageRating: null, reviewCount: total, items, count: items.length, page: 1, pageSize: 10 }
}

function open() {
  return renderPage(<SellerProfilePage />, { route: '/members/m-1', path: '/members/:id', member: STUDENT })
}

describe('SellerProfilePage', () => {
  it('given a profile when the page opens then shows the member name', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/members/m-1/profile': profile(),
      '/members/m-1/reviews?page=1&pageSize=10': reviews(),
    })

    open()

    expect(await screen.findByText('Ana')).toBeVisible()
  })

  it('given reviews when the page opens then shows them', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/members/m-1/profile': profile(),
      '/members/m-1/reviews?page=1&pageSize=10': reviews(
        [
          {
            id: 'rv-1',
            listingId: 'l-1',
            reviewerId: 'u-2',
            rating: 5,
            comment: 'Mulțumesc!',
            createdAt: '2026-01-01T10:00:00Z',
            reviewerName: 'Mario',
            reviewerAvatarUrl: null,
          },
        ],
        1,
      ),
    })

    open()

    expect(await screen.findByText('Mulțumesc!')).toBeVisible()
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/members/m-1/profile': new ApiError(404, 'Member.NotFound', 'nu există'),
      '/members/m-1/reviews?page=1&pageSize=10': reviews(),
    })

    open()

    expect(await screen.findByRole('alert')).toBeVisible()
  })
})
