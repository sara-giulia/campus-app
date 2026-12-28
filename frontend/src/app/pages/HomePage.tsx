import { LatestListings } from '../../features/listings/LatestListings'
import { useT } from '../../i18n/LanguageContext'
import type { TKey } from '../../i18n/ro'
import { useAuth } from '../auth/AuthContext'
import { ArrowRightIcon, ButtonLink } from '../ui'
import { StackedCardDeck, type StackedCardDeckTile } from './StackedCardDeck'
import './home.css'

// Four of the API categories, shown as a stacked card deck (Tinder-style) until listings have photos.
const tiles: readonly StackedCardDeckTile[] = [
  { label: 'home.tile.books' satisfies TKey, category: 'Textbook', tone: 'blue' },
  { label: 'home.tile.electronics' satisfies TKey, category: 'Electronics', tone: 'yellow' },
  { label: 'home.tile.notes' satisfies TKey, category: 'Notes', tone: 'green' },
  { label: 'home.tile.lab' satisfies TKey, category: 'LabEquipment', tone: 'peach' },
]

// Landing page from the sketches (hero + stacked card deck), then the newest listings.
export function HomePage() {
  const { user } = useAuth()
  const t = useT()

  return (
    <>
      <section className="home">
        <div className="home__text">
          <h1 className="home__title">{t('home.title')}</h1>
          <p className="home__lead">{t('home.lead')}</p>

          <div className="home__actions">
            <ButtonLink to="/listings" size="lg">
              {t('home.seeListings')} <ArrowRightIcon size={18} />
            </ButtonLink>
            {user ? (
              <ButtonLink to="/listings/new" size="lg" variant="secondary">
                {t('home.publish')}
              </ButtonLink>
            ) : (
              <ButtonLink to="/login" size="lg" variant="secondary">
                {t('layout.login')}
              </ButtonLink>
            )}
          </div>
        </div>

        <StackedCardDeck tiles={tiles} />
      </section>
      <LatestListings />
    </>
  )
}
