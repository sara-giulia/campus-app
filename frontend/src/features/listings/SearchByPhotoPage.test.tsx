import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { SearchByPhotoPage } from './SearchByPhotoPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))
vi.mock('./useSearchByPhoto', () => ({
  useSearchByPhoto: () => ({
    state: { status: 'idle' as const },
    upload: vi.fn(),
    reset: vi.fn(),
  }),
}))

describe('SearchByPhotoPage', () => {
  it('when the page opens then shows the hero title, lead and a link back to listings', () => {
    renderPage(<SearchByPhotoPage />)

    expect(screen.getByRole('heading', { name: t('searchByPhoto.title') })).toBeVisible()
    expect(screen.getByText(t('searchByPhoto.lead'))).toBeVisible()
    expect(screen.getByRole('link', { name: t('searchByPhoto.backToText') })).toHaveAttribute('href', '/listings')
  })
})
