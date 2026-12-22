import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, ADMIN } from '../../test/render'

vi.mock('./AdminMembersPage', () => ({ AdminMembersPage: () => <p>admin-members-page</p> }))

import { AdminMembersPageRoute } from './lazyPages'

describe('AdminMembersPageRoute', () => {
  it('renders the lazy page', async () => {
    renderPage(<AdminMembersPageRoute />, { member: ADMIN })
    expect(await screen.findByText('admin-members-page')).toBeInTheDocument()
  })
})
