import { Alert, EmptyState, Loading } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { EMPTY_ILLUSTRATION } from '../../shared/illustrations'
import { ListingGrid } from './ListingCard'
import type { PhotoMatchItem, SearchByPhotoState } from './searchByPhotoTypes'

// Right column: the spinner while the CLIP call is in flight, the error alert (503 → the generic
// "feature unavailable" line), the empty state, and the two match groups when the answer is in.
export function SearchByPhotoResults({ state }: { state: SearchByPhotoState }) {
  const t = useT()
  if (state.status === 'loading') return <Loading text={t('searchByPhoto.loading')} />
  if (state.status === 'error') return <Alert tone="error">{state.unavailable ? t('searchByPhoto.unavailable') : state.message}</Alert>
  if (state.status !== 'done') return null

  if (state.visualMatches.length === 0 && state.titleMatches.length === 0) {
    return (
      <EmptyState illustration={EMPTY_ILLUSTRATION} title={t('searchByPhoto.emptyTitle')}>
        {t('searchByPhoto.emptyText')}
      </EmptyState>
    )
  }
  return (
    <>
      {state.visualMatches.length > 0 && (
        <MatchSection
          id="search-photo-visual-heading"
          heading={t('searchByPhoto.visualHeading')}
          count={t('searchByPhoto.visualCount', { count: state.visualMatches.length })}
          items={state.visualMatches}
        />
      )}
      {state.titleMatches.length > 0 && (
        <MatchSection
          id="search-photo-title-heading"
          heading={t('searchByPhoto.titleHeading')}
          count={t('searchByPhoto.titleCount', { count: state.titleMatches.length })}
          items={state.titleMatches}
        />
      )}
    </>
  )
}

function MatchSection({ id, heading, count, items }: { id: string; heading: string; count: string; items: PhotoMatchItem[] }) {
  return (
    <section className="search-photo__section" aria-labelledby={id}>
      <h2 id={id} className="search-photo__section-heading">
        {heading}
      </h2>
      <p className="search-photo__count">{count}</p>
      <ListingGrid
        listings={items.map((item) => ({
          id: item.id,
          title: item.title,
          category: item.category,
          condition: item.condition,
          price: item.price,
        }))}
      />
    </section>
  )
}
