import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, ADMIN, t } from '../../test/render'
import { AuditLogPage } from './AuditLogPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const PATH = '/admin/audit-log?page=1&pageSize=20'

describe('AuditLogPage', () => {
  it('when the page opens then shows the title and the filters', async () => {
    answer('get', { [PATH]: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 1 } })

    renderPage(<AuditLogPage />, { member: ADMIN })

    expect(await screen.findByRole('heading', { name: t('auditLog.title') })).toBeVisible()
    expect(screen.getByLabelText(t('auditLog.filter.action'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('auditLog.refresh') })).toBeVisible()
  })

  it('given no entries and no filters when the page opens then shows the empty state', async () => {
    answer('get', { [PATH]: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 1 } })

    renderPage(<AuditLogPage />, { member: ADMIN })

    expect(await screen.findByText(t('auditLog.emptyTitle'))).toBeVisible()
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', { [PATH]: new ApiError(403, 'Http.403', '') })

    renderPage(<AuditLogPage />, { member: ADMIN })

    expect(await screen.findByText(t('auditLog.error.Http.403'))).toBeVisible()
  })

  it('given entries plural when the page opens then shows the many-count in the toolbar', async () => {
    answer('get', {
      [PATH]: {
        items: [
          {
            id: 'a-1',
            occurredAt: '2026-06-15T12:00:00Z',
            actorId: 'u-1',
            actorName: 'Ana',
            actorRole: 'Admin',
            action: 'ListingHidden',
            targetType: 'Listing',
            targetId: 'l-1',
            details: null,
          },
          {
            id: 'a-2',
            occurredAt: '2026-06-15T12:00:00Z',
            actorId: 'u-1',
            actorName: 'Ana',
            actorRole: 'Admin',
            action: 'ListingHidden',
            targetType: 'Listing',
            targetId: 'l-2',
            details: null,
          },
        ],
        totalCount: 2,
        page: 1,
        pageSize: 20,
        totalPages: 1,
      },
    })

    renderPage(<AuditLogPage />, { member: ADMIN })

    expect(await screen.findByText(t('auditLog.countMany', { count: 2 }))).toBeVisible()
  })

  it('given no entries with filters when the page opens then shows the no-match state', async () => {
    const path = '/admin/audit-log?page=1&pageSize=20&action=ListingHidden'
    answer('get', {
      [path]: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 1 },
      [PATH]: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 1 },
    })

    const { user } = renderPage(<AuditLogPage />, { member: ADMIN })
    await screen.findByText(t('auditLog.emptyTitle'))
    const action = screen.getByLabelText(t('auditLog.filter.action'))
    await user.selectOptions(action, 'ListingHidden')

    expect(await screen.findByText(t('auditLog.noMatchTitle'))).toBeVisible()
  })

  it('given entries when the page opens then shows the count in the toolbar', async () => {
    answer('get', {
      [PATH]: {
        items: [
          {
            id: 'a-1',
            occurredAt: '2026-06-15T12:00:00Z',
            actorId: 'u-1',
            actorName: 'Ana',
            actorRole: 'Admin',
            action: 'ListingHidden',
            targetType: 'Listing',
            targetId: 'l-1',
            details: null,
          },
        ],
        totalCount: 1,
        page: 1,
        pageSize: 20,
        totalPages: 1,
      },
    })

    renderPage(<AuditLogPage />, { member: ADMIN })

    expect(await screen.findByText(t('auditLog.countOne'))).toBeVisible()
  })
})
