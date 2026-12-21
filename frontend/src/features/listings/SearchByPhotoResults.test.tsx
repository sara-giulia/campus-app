import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { SearchByPhotoResults } from './SearchByPhotoResults'
import type { PhotoMatchItem, SearchByPhotoState } from './searchByPhotoTypes'

function match(overrides: Partial<PhotoMatchItem> = {}): PhotoMatchItem {
  return {
    id: 'm-1',
    title: 'Algebra liniară',
    category: 'Textbook',
    condition: 'Good',
    price: 25,
    similarity: 0.82,
    coverPhotoId: null,
    ...overrides,
  }
}

function doneState(visual: PhotoMatchItem[] = [], title: PhotoMatchItem[] = []): SearchByPhotoState {
  return { status: 'done', previewUrl: 'blob:p', visualMatches: visual, titleMatches: title }
}

describe('SearchByPhotoResults', () => {
  it('given the loading state when rendered then shows the loading text', () => {
    renderPage(<SearchByPhotoResults state={{ status: 'loading', previewUrl: 'blob:p' }} />)

    expect(screen.getByText(t('searchByPhoto.loading'))).toBeVisible()
  })

  it('given the idle state when rendered then shows nothing', () => {
    const { container } = renderPage(<SearchByPhotoResults state={{ status: 'idle' }} />)

    expect(container.firstChild).toBeNull()
  })

  it('given an unavailable error when rendered then shows the unavailable message', () => {
    renderPage(<SearchByPhotoResults state={{ status: 'error', previewUrl: null, message: 'x', unavailable: true }} />)

    expect(screen.getByText(t('searchByPhoto.unavailable'))).toBeVisible()
  })

  it('given a plain error when rendered then shows its message', () => {
    renderPage(<SearchByPhotoResults state={{ status: 'error', previewUrl: null, message: 'ceva nu a mers', unavailable: false }} />)

    expect(screen.getByText('ceva nu a mers')).toBeVisible()
  })

  it('given no matches when rendered then shows the empty state', () => {
    renderPage(<SearchByPhotoResults state={doneState([], [])} />)

    expect(screen.getByText(t('searchByPhoto.emptyTitle'))).toBeVisible()
  })

  it('given visual matches when rendered then shows the visual section', () => {
    renderPage(<SearchByPhotoResults state={doneState([match()], [])} />)

    expect(screen.getByRole('heading', { name: t('searchByPhoto.visualHeading') })).toBeVisible()
    expect(screen.getByText(t('searchByPhoto.visualCount', { count: 1 }))).toBeVisible()
  })

  it('given title matches when rendered then shows the title section', () => {
    renderPage(<SearchByPhotoResults state={doneState([], [match({ id: 't-1', title: 'Chimie' })])} />)

    expect(screen.getByRole('heading', { name: t('searchByPhoto.titleHeading') })).toBeVisible()
    expect(screen.getByText(t('searchByPhoto.titleCount', { count: 1 }))).toBeVisible()
  })

  it('given both match groups when rendered then shows both sections', () => {
    renderPage(<SearchByPhotoResults state={doneState([match()], [match({ id: 't-1' })])} />)

    expect(screen.getByRole('heading', { name: t('searchByPhoto.visualHeading') })).toBeVisible()
    expect(screen.getByRole('heading', { name: t('searchByPhoto.titleHeading') })).toBeVisible()
  })
})
