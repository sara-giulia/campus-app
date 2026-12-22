import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { Alert, Button, Card, EmptyState, Loading } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { formatRon } from '../../i18n/format'
import { useCategories } from '../listings/categories'
import { CONDITION_LABELS } from '../listings/types'
import { browseLink, type GetMySavedSearchesResponse, type SavedSearch } from './types'
import './saved-searches.css'

// "Căutări salvate" in the profile: the member's saved searches, each with a link that opens it on
// /listings and a delete button. A notification comes when a new listing matches one of them.
export function SavedSearchesCard() {
  const t = useT()
  const { labelOf } = useCategories()
  const [items, setItems] = useState<SavedSearch[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busyId, setBusyId] = useState<string | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<GetMySavedSearchesResponse>('/members/me/saved-searches', { signal: controller.signal })
      .then((r) => setItems(r.items))
      .catch((err: unknown) => {
        if (!isAbort(err)) setError(errorMessage(err))
      })
    return () => controller.abort()
  }, [])

  async function remove(id: string) {
    setBusyId(id)
    setError(null)
    try {
      await api.delete(`/members/me/saved-searches/${id}`)
      /* v8 ignore next */
      setItems((current) => current?.filter((s) => s.id !== id) ?? null)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusyId(null)
    }
  }

  function describe(search: SavedSearch): string[] {
    const parts: string[] = []
    if (search.keyword) parts.push(t('savedSearches.keyword', { keyword: search.keyword }))
    if (search.category) parts.push(labelOf(search.category))
    if (search.condition) parts.push(CONDITION_LABELS[search.condition])
    if (search.minPrice !== null && search.maxPrice !== null)
      parts.push(t('savedSearches.priceBetween', { min: formatRon(search.minPrice), max: formatRon(search.maxPrice) }))
    else if (search.minPrice !== null) parts.push(t('savedSearches.priceFrom', { min: formatRon(search.minPrice) }))
    else if (search.maxPrice !== null) parts.push(t('savedSearches.priceTo', { max: formatRon(search.maxPrice) }))
    return parts
  }

  return (
    <Card className="profile__card">
      <h2 className="profile__card-title">{t('savedSearches.title')}</h2>
      <p className="profile__two-factor-hint">{t('savedSearches.hint')}</p>
      {error && <Alert tone="error">{error}</Alert>}
      {items === null ? (
        !error && <Loading text={t('savedSearches.loading')} />
      ) : items.length === 0 ? (
        <EmptyState title={t('savedSearches.emptyTitle')}>{t('savedSearches.emptyText')}</EmptyState>
      ) : (
        <ul className="saved-searches">
          {items.map((s) => (
            <li key={s.id} className="saved-searches__item">
              <span className="saved-searches__criteria">{describe(s).join(' · ')}</span>
              <span className="saved-searches__actions">
                <Link to={browseLink(s)}>{t('savedSearches.open')}</Link>
                <Button variant="secondary" size="sm" loading={busyId === s.id} onClick={() => void remove(s.id)}>
                  {t('savedSearches.delete')}
                </Button>
              </span>
            </li>
          ))}
        </ul>
      )}
    </Card>
  )
}
