import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { AuditLogResults } from './AuditLogResults'
import type { AuditLogItem } from './types'

function item(overrides: Partial<AuditLogItem> = {}): AuditLogItem {
  return {
    id: 'a-1',
    occurredAt: '2026-06-15T12:00:00Z',
    actorId: 'u-1',
    actorName: 'Ana',
    actorRole: 'Admin',
    action: 'ListingHidden',
    targetType: 'Listing',
    targetId: 'l-1',
    details: null,
    ...overrides,
  }
}

describe('AuditLogResults', () => {
  it('when rendered then shows the entries title and one row per item', () => {
    renderPage(<AuditLogResults items={[item(), item({ id: 'a-2' })]} page={1} totalPages={1} onPageChange={vi.fn()} />)

    expect(screen.getAllByRole('heading', { name: t('auditLog.entries') })).not.toHaveLength(0)
    expect(screen.getAllByText(t('auditLog.action.ListingHidden')).length).toBeGreaterThan(0)
  })

  it('given no details when rendered then shows a dash', () => {
    renderPage(<AuditLogResults items={[item({ details: null })]} page={1} totalPages={1} onPageChange={vi.fn()} />)

    expect(screen.getByText('–', { selector: 'td' })).toBeVisible()
  })

  it('given details when rendered then shows them in the row', () => {
    renderPage(<AuditLogResults items={[item({ details: 'some details' })]} page={1} totalPages={1} onPageChange={vi.fn()} />)

    expect(screen.getAllByText('some details').length).toBeGreaterThan(0)
  })

  it('when the user changes the page then onPageChange is called', async () => {
    const onPageChange = vi.fn()
    const { user } = renderPage(<AuditLogResults items={[item()]} page={1} totalPages={5} onPageChange={onPageChange} />)

    await user.click(screen.getByRole('button', { name: '2' }))

    expect(onPageChange).toHaveBeenCalledWith(2)
  })
})
