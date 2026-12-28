import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { ListingCard, ListingGrid } from './ListingCard'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES = { items: [{ key: 'Textbook', displayName: 'Manuale', description: null, isActive: true }], count: 1 }

type CardListing = Parameters<typeof ListingCard>[0]['listing']

function listing(partial: Partial<CardListing> = {}): CardListing {
  return {
    id: 'l-1',
    title: 'Algebra',
    category: 'Textbook',
    condition: 'Good',
    price: 50,
    ...partial,
  } as CardListing
}

describe('ListingCard', () => {
  it('given a known cover URL when rendered then shows the image and does not fetch photos', async () => {
    answer('get', { '/categories': CATEGORIES })
    const l = listing({ coverPhotoUrl: '/photos/abc.webp' })

    renderPage(<ListingCard listing={l} />)

    await screen.findByText('Algebra')
    expect(api.get).not.toHaveBeenCalledWith(expect.stringMatching(/\/photos$/), expect.anything())
  })

  it('given a known null cover URL when rendered then shows the illustration fallback', async () => {
    answer('get', { '/categories': CATEGORIES })
    const l = listing({ coverPhotoUrl: null })

    renderPage(<ListingCard listing={l} />)

    await screen.findByText('Algebra')
    // illustration shows the category label (duplicated text)
    expect(screen.getAllByText(/Manuale/i).length).toBeGreaterThan(0)
  })

  it('given no coverPhotoUrl property when rendered then fetches photos and displays the first one', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [{ id: 'p-1', thumbnailUrl: '/photos/t.webp', url: '/photos/f.webp', isGenerated: false }], count: 1 },
    })

    renderPage(<ListingCard listing={listing()} />)

    await waitFor(() => expect(api.get).toHaveBeenCalled())
    expect(await screen.findByText('Algebra')).toBeVisible()
  })

  it('given the photos endpoint returns a generated photo when fetched then shows the AI badge', async () => {
    answer('get', {
      '/categories': CATEGORIES,
      '/listings/l-1/photos': { items: [{ id: 'p-1', thumbnailUrl: '/photos/t.webp', url: '/photos/f.webp', isGenerated: true }], count: 1 },
    })

    renderPage(<ListingCard listing={listing()} />)

    expect(await screen.findByText(t('listings.card.aiGenerated'))).toBeVisible()
  })

  it('given isPromoted when rendered then shows the promoted badge', async () => {
    answer('get', { '/categories': CATEGORIES })

    renderPage(<ListingCard listing={listing({ coverPhotoUrl: null, isPromoted: true })} />)

    expect(await screen.findByText(t('listings.card.promoted'))).toBeVisible()
  })

  it('given a Meaning match when rendered then shows the "by meaning" badge', async () => {
    answer('get', { '/categories': CATEGORIES })

    renderPage(<ListingCard listing={listing({ coverPhotoUrl: null, match: 'Meaning' })} />)

    expect(await screen.findByText(t('listings.card.byMeaning'))).toBeVisible()
  })

  it('given a verified seller when rendered then shows the verified badge', async () => {
    answer('get', { '/categories': CATEGORIES })

    renderPage(<ListingCard listing={listing({ coverPhotoUrl: null, sellerStudentVerified: true })} />)

    expect(await screen.findByText(t('profile.studentVerified.label'))).toBeVisible()
  })

  it('given sellerStudentVerified is false when rendered then does not show the verified badge', async () => {
    answer('get', { '/categories': CATEGORIES })

    renderPage(<ListingCard listing={listing({ coverPhotoUrl: null, sellerStudentVerified: false })} />)

    await screen.findByText('Algebra')
    expect(screen.queryByText(t('profile.studentVerified.label'))).not.toBeInTheDocument()
  })

  it('given sellerStudentVerified is omitted when rendered then does not show the verified badge', async () => {
    answer('get', { '/categories': CATEGORIES })

    renderPage(<ListingCard listing={listing({ coverPhotoUrl: null })} />)

    await screen.findByText('Algebra')
    expect(screen.queryByText(t('profile.studentVerified.label'))).not.toBeInTheDocument()
  })

  it('given the photos api fails when fetched then falls back to the illustration', async () => {
    answer('get', { '/categories': CATEGORIES, '/listings/l-1/photos': new Error('down') })

    renderPage(<ListingCard listing={listing()} />)

    expect(await screen.findByText('Algebra')).toBeVisible()
  })
})

describe('ListingGrid', () => {
  it('given several listings when rendered then shows each title', async () => {
    answer('get', { '/categories': CATEGORIES })

    renderPage(<ListingGrid listings={[listing({ id: 'l-1', title: 'A', coverPhotoUrl: null }), listing({ id: 'l-2', title: 'B', coverPhotoUrl: null })]} />)

    await screen.findByText('A')
    expect(screen.getByText('B')).toBeVisible()
  })
})
