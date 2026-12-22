import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { answer } from '../../test/apiClient'
import { renderPage } from '../../test/render'
import { ReservationThumb } from './ReservationThumb'

vi.mock('../../api/client', () => import('../../test/apiClient'))

describe('ReservationThumb', () => {
  it('given photos exist when fetched then renders the photo', async () => {
    answer('get', {
      '/listings/l-1/photos': { items: [{ id: 'p-1', thumbnailUrl: '/photos/t.webp', url: '/photos/f.webp', isGenerated: false }], count: 1 },
    })

    const { container } = renderPage(<ReservationThumb listingId="l-1" />)

    await waitFor(() => {
      const imgs = container.querySelectorAll('img')
      expect(imgs.length).toBeGreaterThan(0)
    })
  })

  it('given no photos when fetched then renders the illustration', async () => {
    answer('get', { '/listings/l-1/photos': { items: [], count: 0 } })

    const { container } = renderPage(<ReservationThumb listingId="l-1" />)

    await waitFor(() => {
      const art = container.querySelector('.listing-row__thumb--art')
      expect(art).not.toBeNull()
    })
  })

  it('given the photos api fails when fetched then renders the illustration', async () => {
    answer('get', { '/listings/l-1/photos': new Error('down') })

    const { container } = renderPage(<ReservationThumb listingId="l-1" />)

    await waitFor(() => {
      expect(container.querySelector('.listing-row__thumb--art')).not.toBeNull()
    })
  })
})
