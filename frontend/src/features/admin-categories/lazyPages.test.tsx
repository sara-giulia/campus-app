import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, ADMIN } from '../../test/render'

vi.mock('./AdminCategoriesPage', () => ({ AdminCategoriesPage: () => <p>admin-categories-page</p> }))

import { AdminCategoriesPageRoute } from './lazyPages'

describe('AdminCategoriesPageRoute', () => {
  it('renders the lazy page', async () => {
    renderPage(<AdminCategoriesPageRoute />, { member: ADMIN })
    expect(await screen.findByText('admin-categories-page')).toBeInTheDocument()
  })
})
