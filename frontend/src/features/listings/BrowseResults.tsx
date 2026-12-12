import { Alert, EmptyState, Loading, Pagination } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { EMPTY_ILLUSTRATION } from '../../shared/illustrations'
import type { GeolocationState } from '../pickup-points/distance'
import { ListingGrid } from './ListingCard'
import type { GetListingsResponse, ListingSummary } from './types'

type Props = {
  data: GetListingsResponse | null
  error: string | null
  sortedItems: ListingSummary[]
  page: number
  totalPages: number
  onPageChange: (page: number) => void
  closestOn: boolean
  geo: GeolocationState
}

// The right column: the hint strip for the geolocation state, the error, the loading spinner,
// the empty state, the count line, and the grid of results with pagination.
export function BrowseResults({ data, error, sortedItems, page, totalPages, onPageChange, closestOn, geo }: Props) {
  const t = useT()
  return (
    <>
      {error && <Alert tone="error">{error}</Alert>}
      {!error && data === null && <Loading text={t('listings.browse.loading')} />}
      {!error && data !== null && data.totalCount === 0 && (
        <EmptyState illustration={EMPTY_ILLUSTRATION} title={t('listings.browse.noneTitle')}>{t('listings.browse.noneText')}</EmptyState>
      )}
      {closestOn && geo.status === 'loading' && <p className="browse__hint">{t('pickupPoints.distance.checking')}</p>}
      {closestOn && geo.status === 'denied' && <p className="browse__hint">{t('pickupPoints.distance.denied')}</p>}
      {closestOn && (geo.status === 'unavailable' || geo.status === 'error') && (
        <p className="browse__hint">{t('pickupPoints.distance.unavailable')}</p>
      )}
      {closestOn && geo.status === 'ready' && (
        <p className="browse__hint">{t('pickupPoints.browse.sortClosestHint')}</p>
      )}
      {!error && data !== null && data.totalCount > 0 && (
        <>
          <p className="browse__count">
            {data.totalCount === 1 ? t('listings.browse.countOne') : t('listings.browse.countMany', { count: data.totalCount })}
          </p>
          {sortedItems.some((l) => l.match === 'Meaning') && (
            <p className="browse__hint">{t('listings.browse.meaningHint')}</p>
          )}
          <ListingGrid listings={sortedItems} />
          <Pagination page={page} totalPages={totalPages} onChange={onPageChange} />
        </>
      )}
    </>
  )
}
