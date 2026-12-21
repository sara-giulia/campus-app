import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, STUDENT, t } from '../../test/render'
import { ConversationHeader } from './ConversationHeader'
import type { ConversationDetail } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

vi.mock('../blocks/BlockButton', () => ({
  BlockButton: ({ name }: { name: string }) => <button type="button">block-{name}</button>,
}))
vi.mock('../member-reports/ReportMemberButton', () => ({
  ReportMemberButton: ({ name }: { name: string }) => <button type="button">report-{name}</button>,
}))

function conversation(overrides: Partial<ConversationDetail> = {}): ConversationDetail {
  return {
    id: 'c-1',
    listingId: 'l-1',
    listingTitle: 'Algebra',
    listingPrice: 100,
    listingStatus: 'Active',
    sellerId: 's-1',
    sellerName: 'Sara',
    buyerId: 'b-1',
    buyerName: 'Bob',
    sellerAvatarUrl: null,
    buyerAvatarUrl: null,
    createdAt: '2026-01-01T00:00:00Z',
    messages: [],
    offers: [],
    unreadCount: 0,
    ...overrides,
  }
}

describe('ConversationHeader', () => {
  it('given a listing with a price when rendered then shows the title and price', () => {
    renderPage(<ConversationHeader conversation={conversation()} otherId="s-1" otherName="Sara" otherAvatar={null} />, { member: STUDENT })

    expect(screen.getByText('Algebra - 100 lei')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Sara' })).toBeInTheDocument()
  })

  it('given a listing with no price when rendered then shows only the title', () => {
    renderPage(<ConversationHeader conversation={conversation({ listingPrice: null })} otherId="s-1" otherName="Sara" otherAvatar={null} />, {
      member: STUDENT,
    })

    expect(screen.getByText('Algebra')).toBeInTheDocument()
  })

  it('given the header when rendered then shows a link to the listing', () => {
    renderPage(<ConversationHeader conversation={conversation()} otherId="s-1" otherName="Sara" otherAvatar={null} />, { member: STUDENT })

    expect(screen.getByRole('link', { name: t('messages.viewListing') })).toHaveAttribute('href', '/listings/l-1')
  })

  it('given the header when rendered then shows block and report buttons for the other member', () => {
    renderPage(<ConversationHeader conversation={conversation()} otherId="s-1" otherName="Sara" otherAvatar={null} />, { member: STUDENT })

    expect(screen.getByRole('button', { name: 'block-Sara' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'report-Sara' })).toBeInTheDocument()
  })
})
