import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, ADMIN } from '../../test/render'

vi.mock('./AuditLogPage', () => ({ AuditLogPage: () => <p>audit-log-page</p> }))

import { AuditLogPageRoute } from './lazyPages'

describe('AuditLogPageRoute', () => {
  it('renders the lazy audit-log page', async () => {
    renderPage(<AuditLogPageRoute />, { member: ADMIN })
    expect(await screen.findByText('audit-log-page')).toBeInTheDocument()
  })
})
