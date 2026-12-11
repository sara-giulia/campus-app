import type { ReactNode } from 'react'
import { ButtonLink, EmptyState, Pagination } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { EMPTY_ILLUSTRATION } from '../../shared/illustrations'
import type { MyListingItem } from './myListings'

const PAGE_SIZE = 10

type Props = {
  items: MyListingItem[]
  page: number
  onPageChange: (page: number) => void
  renderRow: (listing: MyListingItem) => ReactNode
}

function Section({ id, title, children }: { id: string; title: string; children: ReactNode }) {
  return (
    <section className="listings-section" aria-labelledby={id}>
      <h2 id={id} className="listings-section__title">
        {title}
      </h2>
      {children}
    </section>
  )
}

function PublishedList({ items, page, onPageChange, renderRow }: Props) {
  const t = useT()
  if (items.length === 0) return <p className="field__hint">{t('myListings.publishedEmpty')}</p>

  const totalPages = Math.max(1, Math.ceil(items.length / PAGE_SIZE))
  const safePage = Math.min(page, totalPages)
  const visible = items.slice((safePage - 1) * PAGE_SIZE, safePage * PAGE_SIZE)

  return (
    <div className="listings-list">
      {visible.map(renderRow)}
      <div className="listings-page__footer">
        <Pagination page={safePage} totalPages={totalPages} onChange={onPageChange} />
      </div>
    </div>
  )
}

// Drafts first, all of them; then everything still live (active, reserved, expired, and hidden by an
// Admin), with its status badge and pages; sold listings go in their own section at the bottom, dimmed,
// with only Delete available — nothing to edit, promote or watch on them anymore.
export function MyListingsSections({ items, page, onPageChange, renderRow }: Props) {
  const t = useT()

  if (items.length === 0) {
    return (
      <EmptyState
        illustration={EMPTY_ILLUSTRATION}
        title={t('myListings.emptyTitle')}
        action={<ButtonLink to="/listings/new">{t('myListings.emptyAction')}</ButtonLink>}
      >
        {t('myListings.emptyText')}
      </EmptyState>
    )
  }

  const drafts = items.filter((l) => l.status === 'Draft')
  const sold = items.filter((l) => l.status === 'Sold')
  const published = items.filter((l) => l.status !== 'Draft' && l.status !== 'Sold')

  return (
    <>
      {drafts.length > 0 && (
        <Section id="my-listings-drafts" title={t('myListings.draftsTitle', { count: drafts.length })}>
          <div className="listings-list">{drafts.map(renderRow)}</div>
        </Section>
      )}
      <Section id="my-listings-published" title={t('myListings.publishedTitle', { count: published.length })}>
        <PublishedList items={published} page={page} onPageChange={onPageChange} renderRow={renderRow} />
      </Section>
      {sold.length > 0 && (
        <Section id="my-listings-sold" title={t('myListings.soldTitle', { count: sold.length })}>
          <div className="listings-list">{sold.map(renderRow)}</div>
        </Section>
      )}
    </>
  )
}
