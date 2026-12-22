import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, ADMIN } from '../../test/render'

vi.mock('./AdminDashboardPage', () => ({ AdminDashboardPage: () => <p>admin-dashboard-page</p> }))

import { AdminDashboardPageRoute } from './lazyPages'

describe('AdminDashboardPageRoute', () => {
  it('renders the lazy page', async () => {
    renderPage(<AdminDashboardPageRoute />, { member: ADMIN })
    expect(await screen.findByText('admin-dashboard-page')).toBeInTheDocument()
  })
})
