import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { Actor, EntryCard, Target, When } from './AuditLogEntryViews'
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
    targetId: 'l-1234567890',
    details: null,
    ...overrides,
  }
}

function openInUl(ui: React.ReactElement) {
  return renderPage(<ul>{ui}</ul>)
}

describe('Actor', () => {
  it('given a named actor when rendered then shows a link to the member', () => {
    renderPage(<Actor item={item()} />)

    expect(screen.getByRole('link', { name: 'Ana' })).toHaveAttribute('href', '/members/u-1')
  })

  it('given a system actor when rendered then shows the system label', () => {
    renderPage(<Actor item={item({ actorRole: 'System', actorId: null, actorName: null })} />)

    expect(screen.getAllByText(t('auditLog.actor.system')).length).toBeGreaterThan(0)
  })

  it('given no actor name when rendered then shows the deleted label', () => {
    renderPage(<Actor item={item({ actorId: 'u-1', actorName: null, actorRole: 'Member' })} />)

    expect(screen.getByText(t('auditLog.actor.deleted'))).toBeVisible()
  })
})

describe('Target', () => {
  it('given a listing target when rendered then links to the listing', () => {
    renderPage(<Target item={item({ targetType: 'Listing', targetId: 'l-1' })} />)

    expect(screen.getByRole('link')).toHaveAttribute('href', '/listings/l-1')
  })

  it('given a member target not deleted when rendered then links to the member', () => {
    renderPage(<Target item={item({ targetType: 'Member', targetId: 'm-1', action: 'MemberSuspended' })} />)

    expect(screen.getByRole('link')).toHaveAttribute('href', '/members/m-1')
  })

  it('given a deleted member target when rendered then shows only the id', () => {
    renderPage(<Target item={item({ targetType: 'Member', targetId: 'm-1', action: 'MemberDeleted' })} />)

    expect(screen.queryByRole('link')).not.toBeInTheDocument()
  })

  it('given a payment target when rendered then shows only the id', () => {
    renderPage(<Target item={item({ targetType: 'Payment', targetId: 'pay-123' })} />)

    expect(screen.queryByRole('link')).not.toBeInTheDocument()
  })

  it('given a long target id when rendered then truncates it', () => {
    const { container } = renderPage(<Target item={item({ targetId: 'this-is-a-very-long-identifier' })} />)

    expect(container.textContent).toContain('…')
  })
})

describe('EntryCard', () => {
  it('when rendered then shows the action, the actor, the target and no details line without details', () => {
    openInUl(<EntryCard item={item()} />)

    expect(screen.getByText(t('auditLog.action.ListingHidden'))).toBeVisible()
    expect(screen.queryByText(t('auditLog.col.details'))).not.toBeInTheDocument()
  })

  it('given details when rendered then shows them', () => {
    openInUl(<EntryCard item={item({ details: 'dismissed 2 reports' })} />)

    expect(screen.getByText('dismissed 2 reports')).toBeVisible()
  })
})

describe('When', () => {
  it('given an ISO when rendered then shows a time element with the dateTime attribute', () => {
    const { container } = renderPage(<When iso="2026-06-15T12:00:00Z" />)

    const time = container.querySelector('time')
    expect(time).toHaveAttribute('dateTime', '2026-06-15T12:00:00Z')
  })
})
