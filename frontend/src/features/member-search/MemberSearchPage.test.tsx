import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { MemberSearchPage } from './MemberSearchPage'
import type { GetMembersResponse, MemberSearchItem } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const BASE = '/members?page=1&pageSize=12&sort=name'

function member(overrides: Partial<MemberSearchItem> = {}): MemberSearchItem {
  return {
    id: 'm-1',
    name: 'Ana',
    email: 'ana@test.ro',
    avatarUrl: null,
    memberSince: '2026-01-01T10:00:00Z',
    ...overrides,
  }
}

function listed(items: MemberSearchItem[]): GetMembersResponse {
  return { items, count: items.length, totalCount: items.length, page: 1, pageSize: 12, totalPages: 1 }
}

describe('MemberSearchPage', () => {
  it('when the page opens then shows the title and the search input', async () => {
    answer('get', { [BASE]: listed([member()]) })

    renderPage(<MemberSearchPage />, { member: STUDENT })

    expect(await screen.findByRole('heading', { name: t('memberSearch.title') })).toBeVisible()
    expect(screen.getByRole('searchbox', { name: t('memberSearch.search') })).toBeVisible()
  })

  it('given members when the page opens then shows them', async () => {
    answer('get', { [BASE]: listed([member()]) })

    renderPage(<MemberSearchPage />, { member: STUDENT })

    expect(await screen.findByRole('link', { name: /Ana/ })).toHaveAttribute('href', '/members/m-1')
  })

  it('given no members when the page opens then shows the empty all state', async () => {
    answer('get', { [BASE]: listed([]) })

    renderPage(<MemberSearchPage />, { member: STUDENT })

    expect(await screen.findByText(t('memberSearch.emptyAll'))).toBeVisible()
  })

  it('given a search query when the page opens then shows the empty-with-query text', async () => {
    const path = '/members?page=1&pageSize=12&sort=name&q=xyz'
    answer('get', { [BASE]: listed([member()]), [path]: listed([]) })

    renderPage(<MemberSearchPage />, { route: '/members?q=xyz', member: STUDENT })

    expect(await screen.findByText(t('memberSearch.emptyText', { q: 'xyz' }))).toBeVisible()
  })

  it('given the api fails when the page opens then shows the error', async () => {
    answer('get', { [BASE]: new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<MemberSearchPage />, { member: STUDENT })

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('when the user picks a different sort then calls the api again', async () => {
    const descPath = '/members?page=1&pageSize=12&sort=name_desc'
    answer('get', { [BASE]: listed([member()]), [descPath]: listed([member({ name: 'Zorro' })]) })

    const { user } = renderPage(<MemberSearchPage />, { member: STUDENT })
    await screen.findByRole('link', { name: /Ana/ })

    await user.selectOptions(screen.getByRole('combobox'), 'name_desc')

    expect(await screen.findByRole('link', { name: /Zorro/ })).toBeVisible()
  })

  it('given the user types in the search box when the debounce fires then the api is called with q', async () => {
    const qPath = '/members?page=1&pageSize=12&sort=name&q=ion'
    answer('get', { [BASE]: listed([member()]), [qPath]: listed([member({ id: 'm-2', name: 'Ion' })]) })

    const { user } = renderPage(<MemberSearchPage />, { fakeTimers: true, member: STUDENT })

    await screen.findByRole('link', { name: /Ana/ })

    const input = screen.getByRole('searchbox', { name: t('memberSearch.search') })
    await user.type(input, 'ion')

    expect(await screen.findByRole('link', { name: /Ion/ })).toBeVisible()
    vi.useRealTimers()
  })

  it('given the user submits the form when pressing Enter then triggers the search immediately', async () => {
    const qPath = '/members?page=1&pageSize=12&sort=name&q=ana'
    answer('get', { [BASE]: listed([member()]), [qPath]: listed([member({ id: 'm-3', name: 'AnaX' })]) })

    const { user } = renderPage(<MemberSearchPage />, { member: STUDENT })
    await screen.findByRole('link', { name: /Ana/ })

    const input = screen.getByRole('searchbox', { name: t('memberSearch.search') })
    await user.type(input, 'ana{Enter}')

    expect(await screen.findByRole('link', { name: /AnaX/ })).toBeVisible()
  })

  it('given multiple pages when the user picks page 2 then the api is called with page 2', async () => {
    const page2 = '/members?page=2&pageSize=12&sort=name'
    answer('get', {
      [BASE]: { items: [member()], count: 1, totalCount: 24, page: 1, pageSize: 12, totalPages: 2 },
      [page2]: { items: [member({ id: 'm-4', name: 'Pop' })], count: 1, totalCount: 24, page: 2, pageSize: 12, totalPages: 2 },
    })

    const { user } = renderPage(<MemberSearchPage />, { member: STUDENT })
    await screen.findByRole('link', { name: /Ana/ })

    await user.click(screen.getByRole('button', { name: '2' }))

    expect(await screen.findByRole('link', { name: /Pop/ })).toBeVisible()
  })
})
