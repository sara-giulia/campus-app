import { useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { api } from '../../api/client'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { Alert, Avatar, EmptyState, Loading, PageHeader, Pagination } from '../../app/ui'
import { EMPTY_ILLUSTRATION } from '../../shared/illustrations'
import { formatDate } from '../listings/publicTypes'
import { useT } from '../../i18n/LanguageContext'
import type { TKey } from '../../i18n/ro'
import { MEMBER_SORTS, isMemberSort, type GetMembersResponse, type MemberSort } from './types'
import './member-search.css'

const PAGE_SIZE = 12
const MAX_QUERY_LENGTH = 100
// The results follow the typing, after a short pause.
const TYPING_DELAY_MS = 300

const SORT_LABELS: Record<MemberSort, TKey> = {
  name: 'memberSearch.sort.name',
  name_desc: 'memberSearch.sort.name_desc',
  newest: 'memberSearch.sort.newest',
  oldest: 'memberSearch.sort.oldest',
}

// Search for members by name (an Admin also by email). The search lives in the address
// (?q=…&sort=…&page=2), so the back button and a refresh keep it.
export function MemberSearchPage() {
  const t = useT()
  const [params, setParams] = useSearchParams()
  const searchText = params.get('q') ?? ''
  const sortParam = params.get('sort')
  const sort: MemberSort = isMemberSort(sortParam) ? sortParam : 'name'
  const page = Math.max(1, Number(params.get('page')) || 1)

  const [text, setText] = useState(searchText)
  const [data, setData] = useState<GetMembersResponse | null>(null)
  const [error, setError] = useState<string | null>(null)

  function update(next: { q?: string; sort?: MemberSort; page?: number }, replace = false) {
    const nextQuery = next.q ?? searchText
    const nextSort = next.sort ?? sort
    const nextPage = next.page ?? 1
    const query = new URLSearchParams()
    if (nextQuery) query.set('q', nextQuery)
    if (nextSort !== 'name') query.set('sort', nextSort)
    if (nextPage > 1) query.set('page', String(nextPage))
    setParams(query, { replace })
  }

  // Typing changes the search after a pause; the address is replaced, not pushed, for every word.
  useEffect(() => {
    const trimmed = text.trim()
    if (trimmed === searchText) return
    const timer = setTimeout(() => update({ q: trimmed }, true), TYPING_DELAY_MS)
    return () => clearTimeout(timer)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [text, searchText])

  useEffect(() => {
    const controller = new AbortController()
    const query = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE), sort })
    if (searchText) query.set('q', searchText)
    api
      .get<GetMembersResponse>(`/members?${query}`, { signal: controller.signal })
      .then((result) => {
        setData(result)
        setError(null)
      })
      .catch((err: unknown) => {
        if (!isAbort(err)) setError(errorMessage(err))
      })
    return () => controller.abort()
  }, [searchText, sort, page])

  return (
    <div className="member-search">
      <PageHeader eyebrow={t('memberSearch.eyebrow')} title={t('memberSearch.title')} lead={t('memberSearch.lead')} />

      <form
        className="member-search__bar"
        role="search"
        onSubmit={(e) => {
          e.preventDefault()
          update({ q: text.trim() })
        }}
      >
        <input
          className="member-search__input"
          type="search"
          aria-label={t('memberSearch.search')}
          placeholder={t('memberSearch.placeholder')}
          maxLength={MAX_QUERY_LENGTH}
          value={text}
          onChange={(e) => setText(e.target.value)}
        />
        <label className="member-search__sort">
          <span>{t('memberSearch.sortBy')}</span>
          <select value={sort} onChange={(e) => update({ sort: e.target.value as MemberSort })}>
            {MEMBER_SORTS.map((s) => (
              <option key={s} value={s}>
                {t(SORT_LABELS[s])}
              </option>
            ))}
          </select>
        </label>
      </form>

      {error && <Alert tone="error">{error}</Alert>}
      {!error && data === null && <Loading text={t('memberSearch.loading')} />}
      {!error && data !== null && data.totalCount === 0 && (
        <EmptyState illustration={EMPTY_ILLUSTRATION} title={t('memberSearch.emptyTitle')}>
          {searchText ? t('memberSearch.emptyText', { q: searchText }) : t('memberSearch.emptyAll')}
        </EmptyState>
      )}
      {!error && data !== null && data.totalCount > 0 && (
        <>
          <p className="member-search__count">{t('memberSearch.count', { count: data.totalCount })}</p>
          <ul className="member-search__grid">
            {data.items.map((m) => (
              <li key={m.id}>
                <Link to={`/members/${m.id}`} className="member-card">
                  <Avatar url={m.avatarUrl} initials={m.name.slice(0, 1).toUpperCase()} className="member-card__avatar" />
                  <span className="member-card__body">
                    <strong className="member-card__name">{m.name}</strong>
                    {m.email && <span className="member-card__email">{m.email}</span>}
                    <span className="member-card__since">{t('memberSearch.memberSince', { date: formatDate(m.memberSince) })}</span>
                  </span>
                </Link>
              </li>
            ))}
          </ul>
          <Pagination page={page} totalPages={data.totalPages} onChange={(p) => update({ page: p })} />
        </>
      )}
    </div>
  )
}
