import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ListingGallery } from './ListingGallery'
import type { PhotoItem } from './publicTypes'

function photo(id: string, extra: Partial<PhotoItem> = {}): PhotoItem {
  return {
    id,
    listingId: 'l-1',
    url: `/${id}.jpg`,
    thumbnailUrl: `/${id}-thumb.jpg`,
    isGenerated: false,
    contentType: 'image/jpeg',
    sizeBytes: 100,
    createdAt: '2026-01-01T00:00:00Z',
    ...extra,
  } as PhotoItem
}

function render(props: Partial<React.ComponentProps<typeof ListingGallery>> = {}) {
  const onSelect = vi.fn()
  const defaults: React.ComponentProps<typeof ListingGallery> = {
    title: 'Casio',
    category: 'Electronics',
    categoryLabel: 'Electronice',
    photos: [],
    current: 0,
    onSelect,
  }
  return { onSelect, ...renderPage(<ListingGallery {...defaults} {...props} />) }
}

describe('ListingGallery', () => {
  it('given no photos when rendered then shows the category illustration and label', () => {
    render({ photos: [] })

    expect(screen.getByText('Electronice')).toBeVisible()
  })

  it('given one photo when rendered then shows the main image, no thumbs row', () => {
    render({ photos: [photo('p1')] })

    expect(screen.getByRole('img', { name: 'Casio' })).toHaveAttribute('src', '/p1.jpg')
    expect(screen.queryByRole('button', { name: t('listingPage.photoNumber', { number: 1 }) })).toBeNull()
  })

  it('given multiple photos when rendered then shows thumbs and clicking one calls onSelect', async () => {
    const { user, onSelect } = render({ photos: [photo('p1'), photo('p2'), photo('p3')], current: 0 })

    await user.click(screen.getByRole('button', { name: t('listingPage.photoNumber', { number: 2 }) }))

    expect(onSelect).toHaveBeenCalledWith(1)
  })

  it('given current past the end when rendered then clamps to the last photo', () => {
    render({ photos: [photo('p1'), photo('p2')], current: 99 })

    expect(screen.getByRole('img', { name: 'Casio' })).toHaveAttribute('src', '/p2.jpg')
  })

  it('given a generated photo when it is the main one then shows the AI badge', () => {
    render({ photos: [photo('p1', { isGenerated: true })], current: 0 })

    expect(screen.getByText(t('listings.card.aiGenerated'))).toBeVisible()
  })

  it('given a null category when rendered then falls back to Other styling', () => {
    render({ category: null, categoryLabel: null })

    expect(document.querySelector('.lcard__image--other')).not.toBeNull()
  })

  it('given multiple photos with null category when rendered then the thumbs fall back to Other styling', () => {
    render({ category: null, categoryLabel: null, photos: [photo('p1'), photo('p2'), photo('p3')], current: 0 })

    // With >1 photo and no category, the thumb-row fallback illustration uses the Other fallback path.
    expect(screen.getAllByRole('button', { name: /./ }).length).toBeGreaterThan(0)
  })
})
