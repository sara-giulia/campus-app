import { useT } from '../../i18n/LanguageContext'
import { categoryIllustration } from '../../shared/illustrations'
import { PhotoWithFallback } from '../../shared/PhotoWithFallback'
import { photoSrc, type PhotoItem } from './publicTypes'

type Props = {
  title: string
  category: string | null
  categoryLabel: string | null
  photos: PhotoItem[]
  current: number
  onSelect: (index: number) => void
}

// Main photo + the row of thumbnails. On a missing or broken photo the category illustration
// fills the same spot, so the layout never collapses. The "AI-generated" badge is only shown
// on the main photo and only when the photo is flagged as generated.
export function ListingGallery({ title, category, categoryLabel, photos, current, onSelect }: Props) {
  const t = useT()
  // A deleted photo can leave current past the end.
  const shown = Math.min(current, Math.max(0, photos.length - 1))
  const photo = photos[shown]
  const galleryArt = (
    <>
      <img className="gallery__art" src={categoryIllustration(category ?? '')} alt="" />
      {categoryLabel && <span>{categoryLabel}</span>}
    </>
  )

  return (
    <div className="gallery">
      <div className={`gallery__main lcard__image--${(category ?? 'Other').toLowerCase()}`}>
        {photo ? (
          <PhotoWithFallback src={photoSrc(photo.url)} alt={title} fallback={galleryArt} />
        ) : (
          galleryArt
        )}
        {photo?.isGenerated && (
          <span className="generated-badge" title={t('listingPage.aiGeneratedHint')}>
            {t('listings.card.aiGenerated')}
          </span>
        )}
      </div>
      {photos.length > 1 && (
        <div className="gallery__thumbs">
          {photos.map((p, i) => (
            <button
              key={p.id}
              type="button"
              className={i === shown ? 'gallery__thumb is-current' : 'gallery__thumb'}
              onClick={() => onSelect(i)}
              aria-label={t('listingPage.photoNumber', { number: i + 1 })}
            >
              <PhotoWithFallback
                src={photoSrc(p.thumbnailUrl)}
                loading="lazy"
                fallback={<img className="gallery__thumb-art" src={categoryIllustration(category ?? '')} alt="" />}
              />
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
