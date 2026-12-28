import type { FormEvent } from 'react'
import { Link } from 'react-router'
import { Button } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { VoiceSearchButton } from './VoiceSearchButton'

type Props = {
  searchText: string
  onSearchChange: (value: string) => void
  onSubmit: (event: FormEvent<HTMLFormElement>) => void
}

// The page header: eyebrow, title, lead, the search bar (hero search input + submit) and a link
// to the "search by photo" page. The search textfield is bound to the parent's form state so an
// Apply click from the sidebar sees the latest typed value.
export function BrowseHero({ searchText, onSearchChange, onSubmit }: Props) {
  const t = useT()

  return (
    <section className="browse__hero" aria-labelledby="browse-hero-title">
      <div className="browse__hero-text">
        <p className="browse__hero-eyebrow">{t('listings.browse.eyebrow')}</p>
        <h1 id="browse-hero-title" className="browse__hero-title">
          {t('listings.browse.title')}
        </h1>
        <p className="browse__hero-lead">{t('listings.browse.lead')}</p>
        <form className="browse__hero-search" onSubmit={onSubmit} role="search">
          <span className="browse__hero-search-icon" aria-hidden="true">
            <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
              <circle cx="11" cy="11" r="7" />
              <line x1="21" y1="21" x2="16.65" y2="16.65" />
            </svg>
          </span>
          <input
            className="browse__hero-input"
            type="search"
            aria-label={t('listings.browse.search')}
            placeholder={t('listings.browse.searchPlaceholder')}
            value={searchText}
            onChange={(e) => onSearchChange(e.target.value)}
          />
          <VoiceSearchButton onTranscript={onSearchChange} />
          <Button type="submit" className="browse__hero-submit">
            {t('listings.browse.search')}
          </Button>
        </form>
        <p className="browse__hero-photo-cta">
          <Link to="/listings/search/photo" className="browse__hero-photo-link">
            <svg
              viewBox="0 0 24 24"
              width="18"
              height="18"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              strokeLinecap="round"
              strokeLinejoin="round"
              aria-hidden="true"
            >
              <rect x="3" y="5" width="18" height="14" rx="2" />
              <circle cx="12" cy="12" r="3" />
              <path d="M3 8l3-3h3l2-2h4l2 2h3l3 3" />
            </svg>
            {t('listings.browse.searchByPhoto')}
          </Link>
        </p>
      </div>
    </section>
  )
}
