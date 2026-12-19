import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, ADMIN, t } from '../../test/render'
import { AdminCategoriesPage } from './AdminCategoriesPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES = {
  items: [
    { key: 'Textbook', displayName: 'Manuale', description: 'cărți', isActive: true },
    { key: 'Notes', displayName: 'Notițe', description: null, isActive: false },
  ],
  count: 2,
}

describe('AdminCategoriesPage', () => {
  it('when the page opens then shows the title and each category', async () => {
    answer('get', { '/categories': CATEGORIES })

    renderPage(<AdminCategoriesPage />, { member: ADMIN })

    expect(await screen.findByRole('heading', { name: t('adminCategories.title') })).toBeVisible()
    expect(await screen.findByDisplayValue('Manuale')).toBeVisible()
    expect(screen.getByDisplayValue('Notițe')).toBeVisible()
  })

  it('given the categories api fails when the page opens then shows the error', async () => {
    answer('get', { '/categories': new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<AdminCategoriesPage />, { member: ADMIN })

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })
})
