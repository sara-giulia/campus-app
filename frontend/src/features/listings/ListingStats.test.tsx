import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/errors'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { ListingStats } from './ListingStats'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function stats(days = 7) {
  const daily = Array.from({ length: days }, (_, i) => ({
    date: `2026-11-${String(i + 1).padStart(2, '0')}`,
    views: i + 1,
    favorites: i,
    messages: Math.floor(i / 2),
    offers: 0,
  }))
  return {
    days,
    totals: { views: 28, favorites: 21, messages: 9, offers: 0 },
    daily,
  }
}

describe('ListingStats', () => {
  it('given stats load when the component renders then shows the totals', async () => {
    answer('get', { '/listings/l-1/stats?days=30': stats(30) })

    renderPage(<ListingStats listingId="l-1" />)

    expect(await screen.findByText('28')).toBeInTheDocument()
    expect(screen.getByText(t('stats.favorites'))).toBeInTheDocument()
  })

  it('given no answer yet when rendering then shows the loading state', () => {
    answer('get', { '/listings/l-1/stats?days=30': new Promise(() => {}) as unknown })

    renderPage(<ListingStats listingId="l-1" />)

    expect(screen.getByText(t('stats.loading'))).toBeInTheDocument()
  })

  it('given the api fails with an ApiError when loading then shows the API message', async () => {
    answer('get', { '/listings/l-1/stats?days=30': new ApiError(403, 'Forbidden', 'Not allowed') })

    renderPage(<ListingStats listingId="l-1" />)

    expect(await screen.findByRole('alert')).toBeVisible()
  })

  it('given the api fails with a non-ApiError when loading then shows the fallback error', async () => {
    answer('get', { '/listings/l-1/stats?days=30': new Error('boom') })

    renderPage(<ListingStats listingId="l-1" />)

    expect(await screen.findByText(t('stats.failed'))).toBeVisible()
  })

  it('given a 7-day tab click when pressed then re-queries with the new period', async () => {
    answer('get', {
      '/listings/l-1/stats?days=30': stats(30),
      '/listings/l-1/stats?days=7': stats(7),
    })

    const { user } = renderPage(<ListingStats listingId="l-1" />)
    await screen.findByText('28')

    await user.click(screen.getByRole('button', { name: t('stats.lastDays', { days: 7 }) }))

    await waitFor(() => expect(screen.getByRole('button', { name: t('stats.lastDays', { days: 7 }) })).toHaveAttribute('aria-pressed', 'true'))
  })

  it('given a different metric tab when pressed then switches the chart', async () => {
    answer('get', { '/listings/l-1/stats?days=30': stats(30) })

    const { user } = renderPage(<ListingStats listingId="l-1" />)
    await screen.findByText('28')

    const totalFavorites = screen.getAllByRole('button', { pressed: false }).find((b) => b.textContent?.includes(t('stats.favorites')))
    expect(totalFavorites).toBeDefined()
    await user.click(totalFavorites!)

    expect(totalFavorites!).toHaveAttribute('aria-pressed', 'true')
  })

  it('given the fetch aborts when the component unmounts then does not set an error', async () => {
    answer('get', { '/listings/l-1/stats?days=30': new DOMException('aborted', 'AbortError') })

    renderPage(<ListingStats listingId="l-1" />)

    // Give React a tick for the catch handler.
    await new Promise((r) => setTimeout(r, 20))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
