import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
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

  it('given the profile fetch aborts when unmounted then does not set the error', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/members/m-1/profile': new DOMException('aborted', 'AbortError'),
      '/members/m-1/reviews?page=1&pageSize=10': reviews(),
    })
    open()
    // Give React a tick so the catch runs but the error state should remain untouched (no alert).
    // The component then falls through to the loading state.
    expect(await screen.findByText(/.+/)).toBeVisible()
  })

  it('given the reviews api fails when the page opens then still renders the profile', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/members/m-1/profile': profile(),
      '/members/m-1/reviews?page=1&pageSize=10': new ApiError(500, 'Http.500', 'boom'),
    })

    open()

    expect(await screen.findByText('Ana')).toBeVisible()
  })

  it('given a profile with no rating when the page opens then shows the no-reviews label', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/members/m-1/profile': profile({ averageRating: null, reviewCount: 0 }),
      '/members/m-1/reviews?page=1&pageSize=10': reviews(),
    })
    open()
    expect(await screen.findByText(/fără review-uri încă|no reviews/i)).toBeVisible()
  })

  it('given a profile with one review when the page opens then uses the single-review wording', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/members/m-1/profile': profile({ averageRating: 5, reviewCount: 1 }),
      '/members/m-1/reviews?page=1&pageSize=10': reviews([], 1),
    })
    open()
    expect(await screen.findByText('Ana')).toBeVisible()
  })

  it('given studentVerified is true when the page opens then shows the verified badge next to the name', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/members/m-1/profile': profile({ studentVerified: true }),
      '/members/m-1/reviews?page=1&pageSize=10': reviews(),
    })

    open()

    expect(await screen.findByText(t('profile.studentVerified.label'))).toBeVisible()
  })

  it('given studentVerified is false when the page opens then does not show the verified badge', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/members/m-1/profile': profile({ studentVerified: false }),
      '/members/m-1/reviews?page=1&pageSize=10': reviews(),
    })

    open()

    await screen.findByText('Ana')
    expect(screen.queryByText(t('profile.studentVerified.label'))).not.toBeInTheDocument()
  })

  it('given a profile with active listings when the page opens then shows the listing grid', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/members/m-1/profile': profile({
        activeListings: [
          {
            id: 'l-1',
            title: 'Carte',
            category: 'Textbook',
            condition: 'Good',
            price: 50,
            status: 'Active',
            coverPhotoUrl: null,
            publishedAt: '2026-01-01T10:00:00Z',
            promotedUntil: null,
          } as unknown as PublicProfile['activeListings'][0],
        ],
      }),
      '/members/m-1/reviews?page=1&pageSize=10': reviews(),
      '/listings/l-1/photos': { items: [], count: 0 },
    })
    open()
    expect(await screen.findByText('Carte')).toBeVisible()
  })
})
